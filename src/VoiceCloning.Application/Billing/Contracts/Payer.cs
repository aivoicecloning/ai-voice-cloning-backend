using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public sealed record Payer(string Email, string? Locale, string? PromoCode);
