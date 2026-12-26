namespace VoiceCloning.Api.Contracts;

public sealed record CheckoutResponse(Guid OrderId, Uri Url);
