namespace VoiceCloning.Api.Infrastructure;

public sealed class AdminOptions
{
    public const string Section = "Admin";

    public IReadOnlyList<string> Emails { get; init; } = [];

    public bool IsAdmin(string? email) =>
        email is not null && Emails.Contains(email, StringComparer.OrdinalIgnoreCase);
}
