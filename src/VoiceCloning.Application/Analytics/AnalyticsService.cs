using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public interface IAnalyticsCleanup
{
    Task DeleteAllForUserAsync(Guid userId, CancellationToken ct);
}

public interface IAnalyticsRepository : IAnalyticsCleanup
{
    void Add(AnalyticsEvent analyticsEvent);
    Task<AnalyticsSummary> SummarizeAsync(AnalyticsPeriod period, CancellationToken ct);
    Task<AnalyticsUsersSummary> SummarizeUsersAsync(
        AnalyticsPeriod period, AnalyticsUsersFilter filter, CancellationToken ct);
}

public sealed record TrackEventCommand(
    string Name, string Path, string? Locale, string? Referrer, Guid VisitorId, Guid? UserId, string? Email,
    string? IpAddress, string? Country);

public sealed record NamedCount(string Name, int Count);

public sealed record DailyCount(DateOnly Date, int Visitors, int PageViews);

public sealed record AnalyticsSummary(
    IReadOnlyList<DailyCount> Days, IReadOnlyList<NamedCount> Events, IReadOnlyList<NamedCount> Pages,
    IReadOnlyList<NamedCount> Referrers);

public sealed record AnalyticsPeriod(DateTimeOffset From, DateTimeOffset ToExclusive);

public sealed record AnalyticsUsersFilter(string? User, string? Ip, string? Country, string? Tool);

public sealed record AnalyticsUserRow(
    Guid ActorId, string? Email, string? IpAddress, string? Country, int PageViews, int Events,
    IReadOnlyList<NamedCount> Tools, DateTimeOffset FirstSeen, DateTimeOffset LastSeen);

public sealed record AnalyticsUsersSummary(
    IReadOnlyList<AnalyticsUserRow> Rows, int Total, IReadOnlyList<NamedCount> Countries,
    IReadOnlyList<NamedCount> Tools);

public static class AnalyticsTools
{
    public static readonly string[] Names = ["voice_created", "speech_created"];
}

public interface IAnalyticsTracker
{
    Task TrackAsync(TrackEventCommand command, CancellationToken ct);
}

public interface IAnalyticsQueries
{
    Task<AnalyticsSummary> SummarizeAsync(int days, DateOnly? from, DateOnly? to, CancellationToken ct);
    Task<AnalyticsUsersSummary> SummarizeUsersAsync(
        int days, DateOnly? from, DateOnly? to, AnalyticsUsersFilter filter, CancellationToken ct);
}

internal sealed partial class AnalyticsService(IAnalyticsRepository events, IUnitOfWork unitOfWork, TimeProvider clock)
    : IAnalyticsTracker, IAnalyticsQueries
{
    public async Task TrackAsync(TrackEventCommand command, CancellationToken ct)
    {
        if (!EventName().IsMatch(command.Name) || !command.Path.StartsWith('/') || command.Path.Length > 200
            || command.Locale?.Length > 10)
        {
            throw AppException.Validation("event_invalid", "The event is not valid.");
        }

        events.Add(new AnalyticsEvent(
            command.Name, command.Path, command.Locale, GetHost(command.Referrer), command.VisitorId, command.UserId,
            command.Email?.Length <= 320 ? command.Email : null,
            command.IpAddress?.Length <= 45 ? command.IpAddress : null,
            GetCountry(command.Country), clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
    }

    public Task<AnalyticsSummary> SummarizeAsync(int days, DateOnly? from, DateOnly? to, CancellationToken ct) =>
        events.SummarizeAsync(GetPeriod(days, from, to), ct);

    public Task<AnalyticsUsersSummary> SummarizeUsersAsync(
        int days, DateOnly? from, DateOnly? to, AnalyticsUsersFilter filter, CancellationToken ct) =>
        events.SummarizeUsersAsync(GetPeriod(days, from, to), Normalize(filter), ct);

    private AnalyticsPeriod GetPeriod(int days, DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var end = to ?? today;
        if (end > today) end = today;
        var start = from ?? end.AddDays(1 - Math.Max(days, 1));
        if (start > end)
        {
            throw AppException.Validation("period_invalid", "The period is not valid.");
        }

        return new AnalyticsPeriod(StartOf(start), StartOf(end.AddDays(1)));
    }

    private static DateTimeOffset StartOf(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    private static AnalyticsUsersFilter Normalize(AnalyticsUsersFilter filter) => new(
        Trim(filter.User, 100), Trim(filter.Ip, 45), GetCountry(filter.Country),
        filter.Tool is { } tool && EventName().IsMatch(tool) ? tool : null);

    private static string? Trim(string? value, int maxLength) =>
        value?.Trim() is { Length: > 0 } trimmed ? trimmed[..Math.Min(trimmed.Length, maxLength)] : null;

    private static string? GetCountry(string? country) =>
        country is { Length: 2 } && country.All(char.IsAsciiLetter) ? country.ToUpperInvariant() : null;

    /// <summary>Only the host is kept, because full referrers can carry personal data in the query.</summary>
    private static string? GetHost(string? referrer) =>
        Uri.TryCreate(referrer, UriKind.Absolute, out var uri) && uri.Host.Length is > 0 and <= 200 ? uri.Host : null;

    [GeneratedRegex("^[a-z][a-z_]{1,39}$")]
    private static partial Regex EventName();
}
