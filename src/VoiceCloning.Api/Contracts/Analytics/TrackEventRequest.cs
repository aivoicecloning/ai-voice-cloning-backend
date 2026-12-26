using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

public sealed record TrackEventRequest(
    [Required] string Name, [Required] string Path, string? Locale, string? Referrer, Guid VisitorId);
