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

    public bool IsGuest => GoogleSubject is null && TelegramId is null;

    public static User CreateGuest(DateTimeOffset now) => new() { Id = Guid.CreateVersion7(), CreatedAt = now };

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
