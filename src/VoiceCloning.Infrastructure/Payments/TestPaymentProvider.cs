using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Payments;

/// <summary>Sends the customer straight back to the site, where the order can be confirmed without money.</summary>
internal sealed class TestPaymentProvider(IOptions<BillingOptions> options) : IPaymentProvider
{
    public bool IsTest => options.Value.TestPaymentsEnabled;

    public Task<IReadOnlyDictionary<string, PackagePrice>?> GetPricesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, PackagePrice>?>(null);

    public Task<StartedCheckout> StartAsync(PaymentOrder order, string planCode, Payer payer, Uri returnUrl, CancellationToken ct) =>
        IsTest
            ? Task.FromResult(new StartedCheckout(null, returnUrl))
            : throw new AppException(ErrorKind.Unavailable, "service_unavailable", "Payments are not set up.");

    public Task<OrderState> GetStateAsync(PaymentOrder order, CancellationToken ct) => Task.FromResult(OrderState.Pending);

    public Task CancelSubscriptionAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
}
