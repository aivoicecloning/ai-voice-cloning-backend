using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public sealed record Checkout(Guid OrderId, Uri Url);

public sealed class OrderService(
    IPaymentOrderRepository orders, IPaymentProvider payments, WalletService wallet, IUnitOfWork unitOfWork,
    IOptions<BillingOptions> options, TimeProvider clock, ILogger<OrderService> logger)
{
    public IReadOnlyList<TokenPackage> Packages => options.Value.Packages;

    public async Task<Checkout> CreateAsync(Guid userId, string packageId, Uri returnUrl, CancellationToken ct)
    {
        var package = Packages.FirstOrDefault(p => p.Id == packageId) ?? throw AppException.NotFound("Package");
        var order = new PaymentOrder(
            userId, package.Id, package.Tokens, package.Price, package.Currency, clock.GetUtcNow());
        orders.Add(order);
        await unitOfWork.SaveChangesAsync(ct);
        return new Checkout(order.Id, await payments.CreateCheckoutAsync(order, returnUrl, ct));
    }

    /// <summary>Safe to call repeatedly: payment systems deliver the same notification more than once.</summary>
    public async Task ConfirmPaidAsync(Guid orderId, CancellationToken ct)
    {
        var order = await orders.FindAsync(orderId, ct) ?? throw AppException.NotFound("Order");
        await wallet.CreditPurchaseAsync(order, ct);
        order.MarkPaid(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Order {OrderId} paid, {Tokens} tokens credited", order.Id, order.Tokens);
    }

    public async Task ConfirmTestPaymentAsync(Guid orderId, Guid userId, CancellationToken ct)
    {
        var order = options.Value.TestPaymentsEnabled ? await orders.FindAsync(orderId, ct) : null;
        if (order is null || order.UserId != userId)
        {
            throw AppException.NotFound("Order");
        }

        await ConfirmPaidAsync(orderId, ct);
    }
}
