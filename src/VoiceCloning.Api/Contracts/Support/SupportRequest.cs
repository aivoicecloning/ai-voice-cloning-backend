using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

/// <param name="Email">Needed when the account has none.</param>
public sealed record SupportRequest(
    [Required] string Subject, [Required] string Message, string? Email, IFormFile[]? Images);
