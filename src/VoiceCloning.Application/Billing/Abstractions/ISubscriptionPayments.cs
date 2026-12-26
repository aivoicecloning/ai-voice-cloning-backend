using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface ISubscriptionPayments
{
    Task<bool> WillBePaidAgainAsync(Guid userId, CancellationToken ct);
    Task PayAsync(PaymentOrder order, Guid subscriptionId, SubscriptionPayment payment, CancellationToken ct);
    Task MarkCanceledAsync(Guid subscriptionId, CancellationToken ct);
    Task RevokeAsync(Guid subscriptionId, Guid paymentId, CancellationToken ct);
}
