using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

public sealed record SpeechOrder(Guid VoiceId, [Required] string Text, string? Language, Guid? ProjectId, Guid? TextId);
