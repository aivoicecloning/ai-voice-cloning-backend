namespace VoiceCloning.Application.Analytics;

public sealed record AnalyticsSummary(
    IReadOnlyList<DailyCount> Days, IReadOnlyList<NamedCount> Events, IReadOnlyList<NamedCount> Pages,
    IReadOnlyList<NamedCount> Referrers);
