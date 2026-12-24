using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Billing;

public sealed record Checkout(Guid OrderId, Uri Url);

/// <param name="Email">
/// For the receipt. Asked from people whose account has no email or has one the payment system refuses.
/// </param>
public sealed record NewOrder(string PackageId, string? Email, string? Locale, Uri ReturnUrl);

public enum OrderState
{
    Pending,
    Paid,

    /// <summary>The last attempt to pay was refused. The person can try again.</summary>
    Refused,
}

/// <param name="IsTest">The order waits to be confirmed without money.</param>
public sealed record OrderView(OrderState State, int Tokens, bool IsTest);

public sealed class OrderService(
    IPaymentOrderRepository orders, IPaymentProvider payments, WalletService wallet, IUnitOfWork unitOfWork,
    IOptions<BillingOptions> options, TimeProvider clock, ILogger<OrderService> logger)
{
    private const int MaxEmailLength = 254;

    /// <summary>Tokens come from the settings. The payment provider knows the prices, because it is what charges them.</summary>
    public async Task<IReadOnlyList<TokenPackage>> GetPackagesAsync(CancellationToken ct)
    {
        var packages = options.Value.Packages;
        return await payments.GetPricesAsync(ct) is not { } prices
            ? packages
            : [.. packages.Where(p => prices.ContainsKey(p.Id))
                .Select(p => p with { Price = prices[p.Id].Amount, Currency = prices[p.Id].Currency })];
    }

    public async Task<Checkout> CreateAsync(User user, NewOrder request, CancellationToken ct)
    {
        var email = string.IsNullOrWhiteSpace(request.Email) ? user.Email : request.Email.Trim();
        if (!IsEmail(email))
        {
            throw AppException.Validation("email_invalid", "An email for the receipt is needed.");
        }

        var package = (await GetPackagesAsync(ct)).FirstOrDefault(p => p.Id == request.PackageId)
            ?? throw AppException.NotFound("Package");
        var order = new PaymentOrder(
            user.Id, package.Id, package.Tokens, package.Price, package.Currency, clock.GetUtcNow());
        orders.Add(order);
        await unitOfWork.SaveChangesAsync(ct);

        var returnUrl = AddOrder(request.ReturnUrl, order.Id);
        var started = await payments.StartAsync(order, new Payer(email!, request.Locale), returnUrl, ct);
        order.StartCheckout(started.Id);
        await unitOfWork.SaveChangesAsync(ct);
        return new Checkout(order.Id, started.Url);
    }

    /// <summary>Asks the payment provider about an unpaid order, so that tokens do not wait for its notification.</summary>
    public async Task<OrderView> GetAsync(Guid orderId, Guid userId, CancellationToken ct)
    {
        var order = await FindOwnAsync(orderId, userId, ct);
        if (order.Status == PaymentOrderStatus.Paid)
        {
            return View(OrderState.Paid);
        }

        var state = await payments.GetStateAsync(order, ct);
        if (state == OrderState.Paid)
        {
            await ConfirmPaidAsync(order, ct);
        }

        return View(state);

        OrderView View(OrderState current) => new(current, order.Tokens, payments.IsTest);
    }

    public async Task HandleAsync(PaymentNotification notification, CancellationToken ct)
    {
        var order = await orders.FindAsync(notification.OrderId, ct);
        if (order is null || order.UserId != notification.UserId || order.PackageId != notification.PackageId)
        {
            logger.LogError("A payment notification does not match order {OrderId}", notification.OrderId);
            throw AppException.NotFound("Order");
        }

        if (notification.Refund is not { } refund)
        {
            await ConfirmPaidAsync(order, ct);
            return;
        }

        if (order.Status != PaymentOrderStatus.Paid)
        {
            // Notifications can overtake each other. This one will be delivered again.
            throw new AppException(ErrorKind.Conflict, "order_not_paid", "The order has not been paid yet.");
        }

        var taken = await wallet.TakeBackPurchaseAsync(order, refund, ct);
        logger.LogInformation("Order {OrderId} refunded, {Tokens} tokens taken back", order.Id, taken);
    }

    public async Task ConfirmTestPaymentAsync(Guid orderId, Guid userId, CancellationToken ct)
    {
        var order = await FindOwnAsync(orderId, userId, ct);
        if (!payments.IsTest)
        {
            throw AppException.NotFound("Order");
        }

        await ConfirmPaidAsync(order, ct);
    }

    /// <summary>Safe to call repeatedly: payment systems deliver the same notification more than once.</summary>
    private async Task ConfirmPaidAsync(PaymentOrder order, CancellationToken ct)
    {
        await wallet.CreditPurchaseAsync(order, ct);
        order.MarkPaid(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Order {OrderId} paid, {Tokens} tokens credited", order.Id, order.Tokens);
    }

    private async Task<PaymentOrder> FindOwnAsync(Guid orderId, Guid userId, CancellationToken ct) =>
        await orders.FindAsync(orderId, ct) is { } order && order.UserId == userId
            ? order
            : throw AppException.NotFound("Order");

    private static Uri AddOrder(Uri returnUrl, Guid orderId)
    {
        var separator = returnUrl.Query.Length > 0 ? '&' : '?';
        return new Uri($"{returnUrl.GetLeftPart(UriPartial.Query)}{separator}order={orderId}");
    }

    private static bool IsEmail(string? value) =>
        value is { Length: <= MaxEmailLength } && MailAddress.TryCreate(value, out var address)
        && address.Address == value && address.Host.Contains('.');
}
