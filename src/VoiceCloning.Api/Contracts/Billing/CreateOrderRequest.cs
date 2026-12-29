using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

/// <param name="Email">Needed when the account has none or the payment system refuses the one it has.</param>
/// <param name="TermsVersion">The date of the terms the buyer has agreed to. Nothing is sold without it.</param>
/// <param name="Agreement">The words next to the ticked box, for the confirmation by email.</param>
public sealed record CreateOrderRequest(
    [Required] string PackageId, [Required, MaxLength(300)] string ReturnPath, string? Email,
    [MaxLength(10)] string? Locale, string? PromoCode = null, [MaxLength(3)] string? Currency = null,
    [MaxLength(20)] string? TermsVersion = null, [MaxLength(1500)] string? Agreement = null);
