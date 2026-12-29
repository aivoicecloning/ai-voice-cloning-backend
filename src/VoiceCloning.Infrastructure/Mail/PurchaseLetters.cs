using System.Globalization;
using System.Net.Mail;
using System.Text;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Mail;

/// <summary>Plain text: it can be kept and printed anywhere, and nothing in it can turn into a link or a picture.</summary>
public static class PurchaseLetters
{
    public static MailMessage ComposePurchase(PaymentOrder order, MailOptions options)
    {
        var (texts, prefix) = PurchaseTexts.Find(order.Locale);
        var body = new StringBuilder()
            .Append(texts.Intro).Append("\n\n")
            .Append(Describe(order, texts));
        if (order.Months > 0)
        {
            body.Append(texts.Renews).Append('\n');
        }

        if (order.Agreement is { Length: > 0 } agreement)
        {
            body.Append('\n').Append(texts.Agreed).Append('\n').Append(agreement).Append('\n');
        }

        var site = options.SiteUrl.TrimEnd('/') + prefix;
        body.Append('\n').Append(texts.Withdraw).Append('\n').Append(site).Append("/account/subscriptions\n")
            .Append('\n').Append(texts.Documents).Append('\n').Append(site).Append("/terms\n").Append(site).Append("/refund\n");
        return Compose(order.Email!, $"{texts.Subject}: {FindPlanName(order.PackageId)}", Sign(body, texts, options), options);
    }

    public static MailMessage ComposeWithdrawal(PaymentOrder order, MailOptions options)
    {
        var (texts, _) = PurchaseTexts.Find(order.Locale);
        var body = new StringBuilder()
            .Append(texts.WithdrawalIntro).Append("\n\n")
            .Append(texts.Date).Append(": ").Append(Format(order.WithdrawnAt!.Value)).Append('\n')
            .Append(texts.Name).Append(": ").Append(order.WithdrawalName).Append('\n')
            .Append("Email: ").Append(order.WithdrawalEmail).Append("\n\n")
            .Append(Describe(order, texts)).Append('\n')
            .Append(texts.Next).Append('\n');
        return Compose(order.WithdrawalEmail!, texts.WithdrawalSubject, Sign(body, texts, options), options);
    }

    /// <summary>For the seller, who returns the money.</summary>
    public static MailMessage ComposeNotice(PaymentOrder order, MailOptions options)
    {
        var body = $"""
            Withdrawn: {Format(order.WithdrawnAt!.Value)}
            Name: {order.WithdrawalName}
            Email: {order.WithdrawalEmail}
            Email of the order: {order.Email}
            Order: {order.Id}
            Payment: {order.CheckoutId}
            Paid: {Format(order.PaidAt!.Value)}
            Plan: {order.PackageId}, {FormatPrice(order)}{(order.HasPromo ? " before the promo code" : "")}

            Return the money in the payment system within 14 days. Check there that a subscription is canceled.
            """;
        var mail = Compose(options.To.Length > 0 ? options.To : options.Sender, $"[Withdrawal] {order.PackageId}", body.ReplaceLineEndings("\n"), options);
        mail.ReplyToList.Clear();
        mail.ReplyToList.Add(new MailAddress(order.WithdrawalEmail!));
        return mail;
    }

    private static string Describe(PaymentOrder order, PurchaseTexts texts)
    {
        var text = new StringBuilder()
            .Append(texts.Order).Append(": ").Append(order.Id).Append('\n')
            .Append(texts.Date).Append(": ").Append(Format(order.PaidAt!.Value)).Append('\n')
            .Append(texts.Plan).Append(": ").Append(FindPlanName(order.PackageId)).Append('\n')
            .Append(texts.Tokens).Append(": ").Append(order.Tokens.ToString("N0", Numbers));
        if (order.Months > 0)
        {
            text.Append(' ').Append(texts.PerMonth);
        }

        text.Append('\n');
        // What was paid with a promo code is only known to the payment system.
        if (!order.HasPromo)
        {
            text.Append(texts.Price).Append(": ").Append(FormatPrice(order)).Append('\n');
        }

        return text.ToString();
    }

    private static string Sign(StringBuilder body, PurchaseTexts texts, MailOptions options)
    {
        body.Append("\n--\n").Append(options.SiteName).Append('\n').Append(options.SiteUrl);
        if (options.Seller.Length > 0)
        {
            body.Append('\n').Append(texts.Seller).Append(": ").Append(options.Seller);
        }

        if (options.Contact.Length > 0)
        {
            body.Append('\n').Append(options.Contact);
        }

        return body.ToString();
    }

    private static MailMessage Compose(string to, string subject, string body, MailOptions options)
    {
        var mail = new MailMessage(new MailAddress(options.Sender, options.SiteName, Encoding.UTF8), new MailAddress(to))
        {
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            Body = body,
            BodyEncoding = Encoding.UTF8,
        };
        if (options.Contact.Length > 0)
        {
            mail.ReplyToList.Add(new MailAddress(options.Contact));
        }

        return mail;
    }

    private static readonly NumberFormatInfo Numbers = new() { NumberGroupSeparator = "\u00a0", NumberDecimalSeparator = "." };

    private static string FormatPrice(PaymentOrder order) => $"{order.Price.ToString("N2", Numbers)} {order.Currency}";

    /// <summary>The same for everybody: the time zone of the buyer is not known.</summary>
    private static string Format(DateTimeOffset time) => time.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    private static string FindPlanName(string packageId)
    {
        var name = packageId.Split('-')[0];
        return name == "payg" ? "Pay as You Go" : char.ToUpperInvariant(name[0]) + name[1..];
    }
}
