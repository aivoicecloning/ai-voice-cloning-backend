namespace VoiceCloning.Domain.Identity;

public sealed class User
{
    private User() { }

    public Guid Id { get; private set; }
    public string? GoogleSubject { get; private set; }
    public long? TelegramId { get; private set; }
    public string? Email { get; private set; }
    public string? DisplayName { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// When the person agreed that voice samples and texts may go to third-party services if our own engines fail. Null
    /// without the permission. It belongs to the account, so that every application follows the same rule.
    /// </summary>
    public DateTimeOffset? ExternalAllowedAt { get; private set; }

    public bool AllowsExternal => ExternalAllowedAt is not null;

    public bool IsGuest => GoogleSubject is null && TelegramId is null;

    public static User CreateGuest(DateTimeOffset now) => new() { Id = Guid.CreateVersion7(), CreatedAt = now };

    public void AllowExternal(bool isAllowed, DateTimeOffset now) =>
        ExternalAllowedAt = isAllowed ? ExternalAllowedAt ?? now : null;

    public void LinkGoogle(string subject, string email, string? displayName)
    {
        GoogleSubject = subject;
        Email = email;
        DisplayName = displayName;
    }

    public void LinkTelegram(long telegramId, string? displayName)
    {
        TelegramId = telegramId;
        DisplayName = displayName;
    }
}
