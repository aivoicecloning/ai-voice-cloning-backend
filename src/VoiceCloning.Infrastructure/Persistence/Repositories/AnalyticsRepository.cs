using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Analytics;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class AnalyticsRepository(AppDbContext db) : IAnalyticsRepository
{
    private const string PageView = "page_view";
    private const int TopCount = 20;

    public void Add(AnalyticsEvent analyticsEvent) => db.AnalyticsEvents.Add(analyticsEvent);

    public async Task<AnalyticsSummary> SummarizeAsync(DateTimeOffset from, CancellationToken ct)
    {
        var events = db.AnalyticsEvents.Where(e => e.CreatedAt >= from);
        var pageViews = events.Where(e => e.Name == PageView);

        var days = await pageViews
            .GroupBy(e => DateOnly.FromDateTime(e.CreatedAt.UtcDateTime))
            .Select(g => new { Date = g.Key, Visitors = g.Select(e => e.VisitorId).Distinct().Count(), Views = g.Count() })
            .OrderBy(g => g.Date)
            .ToListAsync(ct);

        return new AnalyticsSummary(
            [.. days.Select(d => new DailyCount(d.Date, d.Visitors, d.Views))],
            await CountAsync(events.Select(e => e.Name), ct),
            await CountAsync(pageViews.Select(e => e.Path), ct),
            await CountAsync(pageViews.Where(e => e.ReferrerHost != null).Select(e => e.ReferrerHost!), ct));
    }

    private static async Task<IReadOnlyList<NamedCount>> CountAsync(IQueryable<string> values, CancellationToken ct)
    {
        var counts = await values
            .GroupBy(value => value)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count)
            .Take(TopCount)
            .ToListAsync(ct);
        return [.. counts.Select(c => new NamedCount(c.Name, c.Count))];
    }
}
