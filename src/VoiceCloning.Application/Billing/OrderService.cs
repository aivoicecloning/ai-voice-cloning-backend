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
/// <param name="Currency">The main one of the package when missing.</param>
public sealed record NewOrder(string PackageId, string? Currency, string? Email, string? Locale, string? PromoCode, Uri ReturnUrl);

public enum OrderState
{
    Pending,
    Paid,

    /// <summary>The last attempt to pay was refused. The person can try again.</summary>
    Refused,
}

/// <param name="IsTest">The order waits to be confirmed without money.</param>
public sealed record OrderView(OrderState State, int Tokens, bool IsTest);

public interface IOrderService
{
    Task<IReadOnlyList<TokenPackage>> GetPackagesAsync(CancellationToken ct);
    Task<Checkout> CreateAsync(User user, NewOrder request, CancellationToken ct);
    Task<OrderView> GetAsync(Guid orderId, Guid userId, CancellationToken ct);
    Task ConfirmTestPaymentAsync(Guid orderId, Guid userId, CancellationToken ct);
}

public interface IPaymentNotificationHandler
{
    Task HandleAsync(GatewayNotification notification, CancellationToken ct);
}

internal sealed class OrderService(
    IPaymentOrderRepository orders, IPaymentProvider payments, IPurchaseBilling wallet,
    ISubscriptionPayments subscriptions, IUnitOfWork unitOfWork,
    IOptions<BillingOptions> options, TimeProvider clock, ILogger<OrderService> logger) : IOrderService, IPaymentNotificationHandler
{
    /// <summary>Tokens come from the settings. The payment provider knows the prices, because it is what charges them.</summary>
    public async Task<IReadOnlyList<TokenPackage>> GetPackagesAsync(CancellationToken ct)
    {
        var packages = options.Value.Packages;
        return await payments.GetPricesAsync(ct) is not { } prices
            ? [.. packages.Select(p => p with { Prices = WithMain(p.Prices, p.Price, p.Currency) })]
            : [.. packages
                // A plan with another period would take money for something else than the page promises.
                .Where(p => prices.TryGetValue(p.Id, out var price) && price.Months == p.Months)
                .Select(p => p with
                {
                    Price = prices[p.Id].Amount, Currency = prices[p.Id].Currency, AcceptsPromo = prices[p.Id].AcceptsPromo,
                    Prices = WithMain(FindOtherPrices(p, prices), prices[p.Id].Amount, prices[p.Id].Currency),
                })];
    }

    private static Dictionary<string, decimal> FindOtherPrices(TokenPackage package, IReadOnlyDictionary<string, PackagePrice> plans) =>
        plans
            .Where(plan => plan.Key == TokenPackage.PlanIn(plan.Value.Currency, package.Id) && plan.Value.Months == package.Months)
            .ToDictionary(plan => plan.Value.Currency, plan => plan.Value.Amount);

    private static Dictionary<string, decimal> WithMain(IReadOnlyDictionary<string, decimal> others, decimal price, string currency) =>
        new(others) { [currency] = price };

    public async Task<Checkout> CreateAsync(User user, NewOrder request, CancellationToken ct)
    {
        var email = string.IsNullOrWhiteSpace(request.Email) ? user.Email : request.Email.Trim();
        if (!EmailAddress.IsValid(email))
        {
            throw AppException.Validation("email_invalid", "An email for the receipt is needed.");
        }

        var package = (await GetPackagesAsync(ct)).FirstOrDefault(p => p.Id == request.PackageId)
            ?? throw AppException.NotFound("Package");
        var currency = request.Currency ?? package.Currency;
        if (!package.Prices.TryGetValue(currency, out var price))
        {
            throw AppException.NotFound("Price");
        }

        var promoCode = string.IsNullOrWhiteSpace(request.PromoCode) ? null : request.PromoCode.Trim();
        if (promoCode is not null && !package.AcceptsPromo)
        {
            throw AppException.Validation("promo_not_allowed", "Promo codes do not work for this package.");
        }

        if (package.Months > 0 && await subscriptions.WillBePaidAgainAsync(user.Id, ct))
        {
            throw new AppException(ErrorKind.Conflict, "already_subscribed", "The current subscription must be canceled first.");
        }

        var order = new PaymentOrder(
            user.Id, package.Id, package.Tokens, package.Months, price, currency, clock.GetUtcNow());
        orders.Add(order);
        await unitOfWork.SaveChangesAsync(ct);

        var returnUrl = AddOrder(request.ReturnUrl, order.Id);
        var planCode = currency == package.Currency ? package.Id : TokenPackage.PlanIn(currency, package.Id);
        var started = await payments.StartAsync(order, planCode, new Payer(email!, request.Locale, promoCode), returnUrl, ct);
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
        if (state != OrderState.Paid)
        {
            return View(state);
        }

        if (order.Months > 0)
        {
            // Until when it is paid is known from the notification, which is already on its way.
            return View(OrderState.Pending);
        }

        await ConfirmPaidAsync(order, null, ct);
        return View(state);

        OrderView View(OrderState current) => new(current, order.Tokens, payments.IsTest);
    }

    public Task HandleAsync(GatewayNotification notification, CancellationToken ct) => notification switch
    {
        PaymentNotification payment => HandleAsync(payment, ct),
        CancellationNotification { SubscriptionId: var id } => subscriptions.MarkCanceledAsync(id, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(notification)),
    };

    private async Task HandleAsync(PaymentNotification notification, CancellationToken ct)
    {
        var order = await orders.FindAsync(notification.OrderId, ct);
        if (order is null || order.UserId != notification.UserId
            || (notification.PlanCode != order.PackageId && notification.PlanCode != TokenPackage.PlanIn(order.Currency, order.PackageId)))
        {
            logger.LogError("A payment notification does not match order {OrderId}", notification.OrderId);
            throw AppException.NotFound("Order");
        }

        if (notification.Refund is not { } refund)
        {
            await ConfirmPaidAsync(order, notification.Subscription, ct);
            return;
        }

        if (order.Status != PaymentOrderStatus.Paid)
        {
            // Notifications can overtake each other. This one will be delivered again.
            throw new AppException(ErrorKind.Conflict, "order_not_paid", "The order has not been paid yet.");
        }

        if (notification.Subscription is { Id: { } subscriptionId, PaymentId: var paymentId })
        {
            // A part of the money is returned as a favour, the subscription goes on.
            if (refund.TotalAmount is null)
            {
                await subscriptions.RevokeAsync(subscriptionId, paymentId, ct);
            }

            return;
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

        var now = clock.GetUtcNow();
        await ConfirmPaidAsync(order, order.Months == 0 ? null : new PaidSubscription(order.Id, order.Id, now, now.AddMonths(order.Months)), ct);
    }

    /// <summary>Safe to call repeatedly: payment systems deliver the same notification more than once.</summary>
    private async Task ConfirmPaidAsync(PaymentOrder order, PaidSubscription? paid, CancellationToken ct)
    {
        if (paid is { Id: { } id, PaidAt: { } paidAt, PaidUntil: { } paidUntil })
        {
            // Renewals come with the order of the first payment.
            await subscriptions.PayAsync(order, id, new SubscriptionPayment(paid.PaymentId, paidAt, paidUntil, order.Months), ct);
        }
        else
        {
            await wallet.CreditPurchaseAsync(order, ct);
        }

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
}
