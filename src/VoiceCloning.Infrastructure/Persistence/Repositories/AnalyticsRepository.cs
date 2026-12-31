using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Analytics;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class AnalyticsRepository(AppDbContext db) : IAnalyticsRepository
{
    private const string PageView = "page_view";
    private const int TopCount = 20;
    private const int RowCount = 100;

    public void Add(AnalyticsEvent analyticsEvent) => db.AnalyticsEvents.Add(analyticsEvent);

    public async Task<AnalyticsSummary> SummarizeAsync(AnalyticsPeriod period, CancellationToken ct)
    {
        var events = InPeriod(period);
        var pageViews = events.Where(e => e.Name == PageView);

        var days = await pageViews
            .GroupBy(e => DateOnly.FromDateTime(e.CreatedAt.UtcDateTime))
            .Select(g => new { Date = g.Key, Visitors = g.Select(e => e.VisitorId).Distinct().Count(), Views = g.Count() })
            .OrderBy(g => g.Date)
            .ToListAsync(ct);

        return new AnalyticsSummary(
            [.. days.Select(d => new DailyCount(d.Date, d.Visitors, d.Views))],
            await CountAsync(events.Select(e => e.Source == null ? e.Name : e.Name + " · " + e.Source), ct),
            await CountAsync(pageViews.Select(e => e.Path), ct),
            await CountAsync(pageViews.Where(e => e.ReferrerHost != null).Select(e => e.ReferrerHost!), ct));
    }

    public async Task<AnalyticsUsersSummary> SummarizeUsersAsync(
        AnalyticsPeriod period, AnalyticsUsersFilter filter, CancellationToken ct)
    {
        var all = InPeriod(period);
        var countries = await CountAsync(all.Where(e => e.Country != null).Select(e => e.Country!), null, ct);
        var candidates = ApplyFilters(all, filter);
        var tools = await CountAsync(candidates.Where(e => AnalyticsTools.Names.Contains(e.Name)).Select(e => e.Name), ct);
        var filtered = candidates;
        if (filter.Tool is { } tool)
        {
            var actorsWithTool = candidates
                .Where(e => e.Name == tool)
                .Select(e => e.UserId ?? e.VisitorId)
                .Distinct();
            filtered = candidates.Where(e => actorsWithTool.Contains(e.UserId ?? e.VisitorId));
        }

        var total = await filtered
            .Select(e => new { ActorId = e.UserId ?? e.VisitorId, e.IpAddress, e.Country })
            .Distinct()
            .CountAsync(ct);

        var groups = filtered.GroupBy(e => new
        {
            ActorId = e.UserId ?? e.VisitorId,
            e.IpAddress,
            e.Country,
        });
        var rows = await groups
            .Select(g => new
            {
                g.Key.ActorId,
                Email = g.Max(e => e.Email),
                g.Key.IpAddress,
                g.Key.Country,
                PageViews = g.Count(e => e.Name == PageView),
                Events = g.Count(e => e.Name != PageView),
                FirstSeen = g.Min(e => e.CreatedAt),
                LastSeen = g.Max(e => e.CreatedAt),
            })
            .OrderByDescending(row => row.LastSeen)
            .Take(RowCount)
            .ToListAsync(ct);

        var actorIds = rows.Select(row => row.ActorId).ToArray();
        var toolCounts = await filtered
            .Where(e => AnalyticsTools.Names.Contains(e.Name) && actorIds.Contains(e.UserId ?? e.VisitorId))
            .GroupBy(e => new
            {
                ActorId = e.UserId ?? e.VisitorId,
                e.IpAddress,
                e.Country,
                e.Name,
            })
            .Select(g => new
            {
                g.Key.ActorId,
                g.Key.IpAddress,
                g.Key.Country,
                g.Key.Name,
                Count = g.Count(),
            })
            .ToListAsync(ct);

        var countsByRow = toolCounts.ToLookup(
            count => (count.ActorId, count.IpAddress, count.Country),
            count => new NamedCount(count.Name, count.Count));
        var result = rows.Select(row => new AnalyticsUserRow(
            row.ActorId, row.Email, row.IpAddress, row.Country, row.PageViews, row.Events,
            [.. countsByRow[(row.ActorId, row.IpAddress, row.Country)]
                .OrderByDescending(count => count.Count)
                .ThenBy(count => count.Name)],
            row.FirstSeen, row.LastSeen)).ToList();
        return new AnalyticsUsersSummary(await WithAccountEmailsAsync(result, all, ct), total, countries, tools);
    }

    /// <summary>
    /// Rows whose events were sent before the browser connected to an account borrow the email of the account the
    /// same browser signed into; the copy carried by the events themselves always wins.
    /// </summary>
    private async Task<List<AnalyticsUserRow>> WithAccountEmailsAsync(
        List<AnalyticsUserRow> rows, IQueryable<AnalyticsEvent> events, CancellationToken ct)
    {
        var missing = rows.Where(row => row.Email is null).Select(row => row.ActorId).Distinct().ToArray();
        if (missing.Length == 0) return rows;

        var links = await events
            .Where(e => e.UserId != null && missing.Contains(e.VisitorId))
            .Select(e => new { e.VisitorId, UserId = e.UserId!.Value, e.CreatedAt })
            .ToListAsync(ct);
        var userIdByVisitor = links
            .GroupBy(link => link.VisitorId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(link => link.CreatedAt).First().UserId);
        var userIds = missing.Select(actor => userIdByVisitor.GetValueOrDefault(actor, actor)).Distinct().ToArray();
        var emails = await db.Users
            .Where(user => userIds.Contains(user.Id) && user.Email != null)
            .Select(user => new { user.Id, user.Email })
            .ToDictionaryAsync(user => user.Id, user => user.Email!, ct);

        return
        [
            .. rows.Select(row =>
            {
                if (row.Email is not null) return row;
                var userId = userIdByVisitor.GetValueOrDefault(row.ActorId, row.ActorId);
                return emails.TryGetValue(userId, out var email) ? row with { Email = email } : row;
            }),
        ];
    }

    public async Task DeleteAllForUserAsync(Guid userId, CancellationToken ct) =>
        await db.AnalyticsEvents.Where(e => e.UserId == userId).ExecuteDeleteAsync(ct);

    private IQueryable<AnalyticsEvent> InPeriod(AnalyticsPeriod period) =>
        db.AnalyticsEvents.Where(e => e.CreatedAt >= period.From && e.CreatedAt < period.ToExclusive);

    private IQueryable<AnalyticsEvent> ApplyFilters(IQueryable<AnalyticsEvent> events, AnalyticsUsersFilter filter)
    {
        if (filter.User is { } user)
        {
            var pattern = LikeContains(user);
            // Events counted by the server carry only the account.
            var accounts = db.Users.Where(u => u.Email != null && EF.Functions.ILike(u.Email, pattern)).Select(u => u.Id);
            var hasId = Guid.TryParse(user, out var id);
            events = events.Where(e =>
                (hasId && (e.UserId == id || e.VisitorId == id))
                || (e.Email != null && EF.Functions.ILike(e.Email, pattern))
                || (e.UserId != null && accounts.Contains(e.UserId.Value)));
        }

        if (filter.Ip is { } ip)
        {
            var pattern = LikeContains(ip);
            events = events.Where(e => e.IpAddress != null && EF.Functions.ILike(e.IpAddress, pattern));
        }

        if (filter.Country is { } country) events = events.Where(e => e.Country == country);
        return events;
    }

    private static string LikeContains(string value) =>
        $"%{value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";

    private static Task<IReadOnlyList<NamedCount>> CountAsync(IQueryable<string> values, CancellationToken ct) =>
        CountAsync(values, TopCount, ct);

    private static async Task<IReadOnlyList<NamedCount>> CountAsync(IQueryable<string> values, int? limit, CancellationToken ct)
    {
        var grouped = values
            .GroupBy(value => value)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count);
        var counts = await (limit is { } top ? grouped.Take(top) : grouped).ToListAsync(ct);
        return [.. counts.Select(c => new NamedCount(c.Name, c.Count))];
    }
}
