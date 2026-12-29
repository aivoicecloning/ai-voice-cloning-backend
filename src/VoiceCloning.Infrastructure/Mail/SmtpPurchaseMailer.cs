using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Mail;

public sealed class SmtpPurchaseMailer(IOptions<MailOptions> options) : IPurchaseMailer
{
    private readonly MailOptions _options = options.Value;

    public bool IsReady => _options.IsReady;

    public async Task SendPurchaseAsync(PaymentOrder order, CancellationToken ct)
    {
        using var mail = PurchaseLetters.ComposePurchase(order, _options);
        await SmtpSender.SendAsync(mail, _options, ct);
    }

    public async Task SendWithdrawalAsync(PaymentOrder order, CancellationToken ct)
    {
        using var notice = PurchaseLetters.ComposeNotice(order, _options);
        await SmtpSender.SendAsync(notice, _options, ct);
        using var mail = PurchaseLetters.ComposeWithdrawal(order, _options);
        await SmtpSender.SendAsync(mail, _options, ct);
    }
}
