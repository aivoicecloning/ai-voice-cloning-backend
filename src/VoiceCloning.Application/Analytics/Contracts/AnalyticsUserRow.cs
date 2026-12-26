using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public sealed record AnalyticsUserRow(
    Guid ActorId, string? Email, string? IpAddress, string? Country, int PageViews, int Events,
    IReadOnlyList<NamedCount> Tools, DateTimeOffset FirstSeen, DateTimeOffset LastSeen);
