using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

/// <param name="Locale">The language of the page.</param>
public sealed record UninstallFeedbackRequest([Required] string Text, [MaxLength(10)] string? Locale);
