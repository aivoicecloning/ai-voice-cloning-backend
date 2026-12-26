namespace VoiceCloning.Application.Analytics;

public sealed record DailyCount(DateOnly Date, int Visitors, int PageViews);
