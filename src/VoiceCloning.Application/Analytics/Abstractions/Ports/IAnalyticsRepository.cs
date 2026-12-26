using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public interface IAnalyticsRepository : IAnalyticsCleanup
{
    void Add(AnalyticsEvent analyticsEvent);
    Task<AnalyticsSummary> SummarizeAsync(AnalyticsPeriod period, CancellationToken ct);
    Task<AnalyticsUsersSummary> SummarizeUsersAsync(
        AnalyticsPeriod period, AnalyticsUsersFilter filter, CancellationToken ct);
}
