namespace VoiceCloning.Domain.Billing;

/// <summary>What the buyer has agreed to before paying, and where it is confirmed.</summary>
/// <param name="TermsVersion">The date of the terms.</param>
/// <param name="Agreement">The words next to the ticked box. Missing from older versions of the clients.</param>
public sealed record OrderConsent(string TermsVersion, string? Agreement, string Email, string? Locale, bool HasPromo);
