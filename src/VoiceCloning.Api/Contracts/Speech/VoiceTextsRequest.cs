using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

public sealed record VoiceTextsRequest(
    [Required] IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool AllowExternal, bool Again);
