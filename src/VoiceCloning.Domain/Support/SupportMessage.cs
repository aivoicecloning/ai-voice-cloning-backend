namespace VoiceCloning.Domain.Support;

/// <summary>What a person has written to the support. The answer goes to the email address.</summary>
public sealed class SupportMessage
{
    private SupportMessage() { }

    public SupportMessage(Guid id, Guid userId, string email, string subject, string text, IEnumerable<string> imageKeys, DateTimeOffset now)
    {
        Id = id;
        UserId = userId;
        Email = email;
        Subject = subject;
        Text = text;
        ImageKeys = [.. imageKeys];
        CreatedAt = now;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Email { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public string Text { get; private set; } = "";
    public string[] ImageKeys { get; private set; } = [];
    public DateTimeOffset CreatedAt { get; private set; }
}
