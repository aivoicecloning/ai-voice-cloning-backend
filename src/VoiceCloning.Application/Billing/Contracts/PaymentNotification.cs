using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <param name="Refund">Missing when the notification says that the order is paid.</param>
/// <param name="Subscription">Missing for a single purchase.</param>
public sealed record PaymentNotification(
    Guid OrderId, Guid UserId, string PlanCode, OrderRefund? Refund, PaidSubscription? Subscription) : GatewayNotification;
