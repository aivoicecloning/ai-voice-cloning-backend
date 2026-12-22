namespace VoiceCloning.Domain.Analytics;

/// <summary>A product event. IP addresses and user agents are deliberately not stored.</summary>
public sealed class AnalyticsEvent
{
    private AnalyticsEvent() { }

    public AnalyticsEvent(string name, string path, string? locale, string? referrerHost, Guid visitorId, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        Name = name;
        Path = path;
        Locale = locale;
        ReferrerHost = referrerHost;
        VisitorId = visitorId;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Path { get; private set; } = "";
    public string? Locale { get; private set; }
    public string? ReferrerHost { get; private set; }

    /// <summary>Random identifier kept in the browser; not linked to the account.</summary>
    public Guid VisitorId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
