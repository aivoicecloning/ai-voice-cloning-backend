using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public sealed record TrackEventCommand(
    string Name, string Path, string? Locale, string? Referrer, Guid VisitorId, Guid? UserId, string? Email,
    string? IpAddress, string? Country);
