using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

/// <param name="Email">Needed when the account has none.</param>
public sealed record SupportRequest(
    [Required] string Subject, [Required] string Message, string? Email, IFormFile[]? Images);
