using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Payments;

/// <summary>Sends the customer straight back to the site, where the order can be confirmed without money.</summary>
internal sealed class TestPaymentProvider : IPaymentProvider
{
    public Task<Uri> CreateCheckoutAsync(PaymentOrder order, Uri returnUrl, CancellationToken ct) =>
        Task.FromResult(new UriBuilder(returnUrl) { Query = $"order={order.Id}" }.Uri);
}
