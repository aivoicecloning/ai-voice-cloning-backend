using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

/// <param name="AllowExternal">Only for older applications. Without it the permission saved in the account counts.</param>
public sealed record CreateSpeechRequest(
    Guid VoiceId, [Required] string Text, string? Language, bool? AllowExternal, Guid? ProjectId, Guid? TextId,
    [Range(0, int.MaxValue)] int? Seed = null);
