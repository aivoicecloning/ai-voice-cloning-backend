using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Support;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Infrastructure.Mail;

public sealed class SmtpSupportMailer(IOptions<MailOptions> options) : ISupportMailer
{
    private readonly MailOptions _options = options.Value;

    public bool IsReady => _options is { Host.Length: > 0, User.Length: > 0, Password.Length: > 0 };

    public async Task SendAsync(SupportMessage message, CancellationToken ct)
    {
        using var mail = Compose(message, _options);
        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(_options.User, _options.Password),
        };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        await client.SendMailAsync(mail, limit.Token);
    }

    /// <summary>"Reply" in the mailbox writes to the person.</summary>
    public static MailMessage Compose(SupportMessage message, MailOptions options)
    {
        var text = new StringBuilder(message.Text).Append("\n\n--\n").Append(message.Email);
        if (message.ImageKeys.Length > 0)
        {
            text.Append("\nImages: ").Append(message.ImageKeys.Length);
        }

        if (options.SiteUrl.Length > 0)
        {
            text.Append('\n').Append(options.SiteUrl.TrimEnd('/')).Append("/admin");
        }

        // A line break would start another header.
        var subject = string.Concat(message.Subject.Select(c => char.IsControl(c) ? ' ' : c));
        var mail = new MailMessage(options.User, options.To.Length > 0 ? options.To : options.User)
        {
            Subject = $"[Support] {subject}",
            SubjectEncoding = Encoding.UTF8,
            Body = text.ToString(),
            BodyEncoding = Encoding.UTF8,
        };
        mail.ReplyToList.Add(new MailAddress(message.Email));
        return mail;
    }
}
