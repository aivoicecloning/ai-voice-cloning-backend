namespace VoiceCloning.Application.Analytics;

public interface IAnalyticsQueries
{
    Task<AnalyticsSummary> SummarizeAsync(int days, DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<AnalyticsUsersSummary> SummarizeUsersAsync(
        int days, DateOnly? from, DateOnly? to, AnalyticsUsersFilter filter, CancellationToken ct);
}
