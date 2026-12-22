using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public interface IAnalyticsRepository
{
    void Add(AnalyticsEvent analyticsEvent);
    Task<AnalyticsSummary> SummarizeAsync(DateTimeOffset from, CancellationToken ct);
}

public sealed record TrackEventCommand(string Name, string Path, string? Locale, string? Referrer, Guid VisitorId);

public sealed record NamedCount(string Name, int Count);

public sealed record DailyCount(DateOnly Date, int Visitors, int PageViews);

public sealed record AnalyticsSummary(
    IReadOnlyList<DailyCount> Days, IReadOnlyList<NamedCount> Events, IReadOnlyList<NamedCount> Pages,
    IReadOnlyList<NamedCount> Referrers);

public sealed partial class AnalyticsService(IAnalyticsRepository events, IUnitOfWork unitOfWork, TimeProvider clock)
{
    private const int MaxDays = 90;

    public async Task TrackAsync(TrackEventCommand command, CancellationToken ct)
    {
        if (!EventName().IsMatch(command.Name) || !command.Path.StartsWith('/') || command.Path.Length > 200
            || command.Locale?.Length > 10)
        {
            throw AppException.Validation("event_invalid", "The event is not valid.");
        }

        events.Add(new AnalyticsEvent(
            command.Name, command.Path, command.Locale, GetHost(command.Referrer), command.VisitorId, clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
    }

    public Task<AnalyticsSummary> SummarizeAsync(int days, CancellationToken ct) =>
        events.SummarizeAsync(clock.GetUtcNow().AddDays(-Math.Clamp(days, 1, MaxDays)), ct);

    /// <summary>Only the host is kept, because full referrers can carry personal data in the query.</summary>
    private static string? GetHost(string? referrer) =>
        Uri.TryCreate(referrer, UriKind.Absolute, out var uri) && uri.Host.Length is > 0 and <= 200 ? uri.Host : null;

    [GeneratedRegex("^[a-z][a-z_]{1,39}$")]
    private static partial Regex EventName();
}
