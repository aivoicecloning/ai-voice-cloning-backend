using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

/// <param name="Email">Needed when the account has none or the payment system refuses the one it has.</param>
/// <param name="TermsVersion">The date of the terms the buyer has agreed to. Missing from older versions of the clients.</param>
public sealed record CreateOrderRequest(
    [Required] string PackageId, [Required, MaxLength(300)] string ReturnPath, string? Email,
    [MaxLength(10)] string? Locale, string? PromoCode = null, [MaxLength(3)] string? Currency = null,
    [MaxLength(20)] string? TermsVersion = null);
