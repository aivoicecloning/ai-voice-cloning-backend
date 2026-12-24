namespace VoiceCloning.Infrastructure.Mail;

/// <summary>The mailbox that tells the support about new messages. Without it they are only on the page /admin.</summary>
public sealed class MailOptions
{
    public const string Section = "Mail";

    public string Host { get; init; } = "";

    /// <summary>The connection is always encrypted with STARTTLS.</summary>
    public int Port { get; init; } = 587;

    public string User { get; init; } = "";
    public string Password { get; init; } = "";

    /// <summary>Who is told. The mailbox itself when empty.</summary>
    public string To { get; init; } = "";

    /// <summary>For the link to the page with all messages.</summary>
    public string SiteUrl { get; init; } = "";
}
