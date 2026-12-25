namespace VoiceCloning.Domain.Analytics;

/// <summary>A product event, connected to the account when the visitor is signed in.</summary>
public sealed class AnalyticsEvent
{
    private AnalyticsEvent() { }

    public AnalyticsEvent(
        string name, string path, string? locale, string? referrerHost, Guid visitorId, Guid? userId, string? email,
        string? ipAddress, string? country, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        Name = name;
        Path = path;
        Locale = locale;
        ReferrerHost = referrerHost;
        VisitorId = visitorId;
        UserId = userId;
        Email = email;
        IpAddress = ipAddress;
        Country = country;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Path { get; private set; } = "";
    public string? Locale { get; private set; }
    public string? ReferrerHost { get; private set; }

    /// <summary>Random identifier kept in the browser.</summary>
    public Guid VisitorId { get; private set; }

    /// <summary>The account of the visitor when the event was sent; null while they are not using one.</summary>
    public Guid? UserId { get; private set; }

    /// <summary>Copied from the session because analytics must not depend on the identity module.</summary>
    public string? Email { get; private set; }

    public string? IpAddress { get; private set; }

    /// <summary>Two letters given by the network in front of the site.</summary>
    public string? Country { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
