using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

/// <param name="Email">Needed when the account has none or the payment system refuses the one it has.</param>
public sealed record CreateOrderRequest(
    [Required] string PackageId, [Required, MaxLength(300)] string ReturnPath, string? Email,
    [MaxLength(10)] string? Locale, string? PromoCode = null, [MaxLength(3)] string? Currency = null);
