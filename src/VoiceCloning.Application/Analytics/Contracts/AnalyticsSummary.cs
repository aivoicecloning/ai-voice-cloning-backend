using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public sealed record AnalyticsSummary(
    IReadOnlyList<DailyCount> Days, IReadOnlyList<NamedCount> Events, IReadOnlyList<NamedCount> Pages,
    IReadOnlyList<NamedCount> Referrers);
