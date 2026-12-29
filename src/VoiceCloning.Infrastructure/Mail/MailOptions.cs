namespace VoiceCloning.Infrastructure.Mail;

/// <summary>The mailbox that writes to buyers and tells the support about new messages. Without it nothing is sent.</summary>
public sealed class MailOptions
{
    public const string Section = "Mail";

    public string Host { get; init; } = "";

    /// <summary>The connection is always encrypted with STARTTLS.</summary>
    public int Port { get; init; } = 587;

    public string User { get; init; } = "";
    public string Password { get; init; } = "";

    /// <summary>The address of the sender. The user when empty: at mailboxes both are the same, at mail services not.</summary>
    public string From { get; init; } = "";

    /// <summary>Where the answers of buyers go. The sender when empty.</summary>
    public string Contact { get; init; } = "";

    /// <summary>The names of the service and of the seller in the letters to buyers.</summary>
    public string SiteName { get; init; } = "Voice Cloning";
    public string Seller { get; init; } = "";

    /// <summary>Who is told. The mailbox itself when empty.</summary>
    public string To { get; init; } = "";

    /// <summary>For the links in the letters.</summary>
    public string SiteUrl { get; init; } = "";

    public bool IsReady => Host.Length > 0 && User.Length > 0 && Password.Length > 0;
    public string Sender => From.Length > 0 ? From : User;
}
