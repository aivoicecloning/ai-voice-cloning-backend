using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

public sealed record CreateSpeechRequest(
    Guid VoiceId, [Required] string Text, string? Language, bool AllowExternal, Guid? ProjectId, Guid? TextId);
