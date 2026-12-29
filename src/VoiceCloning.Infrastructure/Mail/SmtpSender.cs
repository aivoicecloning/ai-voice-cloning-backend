using System.Net;
using System.Net.Mail;

namespace VoiceCloning.Infrastructure.Mail;

internal static class SmtpSender
{
    public static async Task SendAsync(MailMessage mail, MailOptions options, CancellationToken ct)
    {
        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(options.User, options.Password),
        };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        await client.SendMailAsync(mail, limit.Token);
    }
}
