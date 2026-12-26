using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

public sealed record MergeTextsRequest([Required] IReadOnlyList<Guid> TextIds);
