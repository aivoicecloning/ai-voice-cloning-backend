namespace VoiceCloning.Application.Billing;

public sealed record CancellationNotification(Guid SubscriptionId) : GatewayNotification;
