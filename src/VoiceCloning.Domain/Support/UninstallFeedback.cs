namespace VoiceCloning.Domain.Support;

/// <summary>Why a person has removed the browser extension. It is not known who that was.</summary>
public sealed class UninstallFeedback
{
    private UninstallFeedback() { }

    public UninstallFeedback(string text, string? locale, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        Text = text;
        Locale = locale;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }
    public string Text { get; private set; } = "";

    /// <summary>The language of the page.</summary>
    public string? Locale { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
