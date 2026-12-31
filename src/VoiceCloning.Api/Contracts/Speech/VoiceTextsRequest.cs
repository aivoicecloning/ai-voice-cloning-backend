using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

/// <param name="AllowExternal">Only for older applications. Without it the permission saved in the account counts.</param>
public sealed record VoiceTextsRequest(
    [Required] IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool? AllowExternal, bool Again,
    [Range(0, int.MaxValue)] int? Seed = null);
