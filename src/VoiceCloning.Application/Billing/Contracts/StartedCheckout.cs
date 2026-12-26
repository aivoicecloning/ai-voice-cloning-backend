using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <param name="Id">The name of the payment at the provider. Missing for test payments.</param>
public sealed record StartedCheckout(string? Id, Uri Url);
