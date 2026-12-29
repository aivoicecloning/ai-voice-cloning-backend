namespace VoiceCloning.Application.Billing;

/// <param name="Email">
/// For the receipt. Asked from people whose account has no email or has one the payment system refuses.
/// </param>
/// <param name="Currency">The main one of the package when missing.</param>
/// <param name="TermsVersion">The date of the terms the buyer has agreed to. Nothing is sold without it.</param>
/// <param name="Agreement">The words next to the ticked box.</param>
public sealed record NewOrder(string PackageId, string? Currency, string? Email, string? Locale, string? PromoCode, Uri ReturnUrl,
    string? TermsVersion, string? Agreement);
