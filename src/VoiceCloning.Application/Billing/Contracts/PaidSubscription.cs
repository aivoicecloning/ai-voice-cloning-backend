using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <param name="PaidUntil">Missing when the notification is about a refund.</param>
public sealed record PaidSubscription(Guid? Id, Guid PaymentId, DateTimeOffset? PaidAt, DateTimeOffset? PaidUntil);
