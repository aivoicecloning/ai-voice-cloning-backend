namespace VoiceCloning.Application.Billing;

public sealed record Checkout(Guid OrderId, Uri Url);
