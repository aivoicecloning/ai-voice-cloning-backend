using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <summary>An accepted but irrelevant event has no notification.</summary>
public sealed record NotificationResult(NotificationStatus Status, GatewayNotification? Notification = null);
