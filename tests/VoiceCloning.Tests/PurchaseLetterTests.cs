using System.Net.Mail;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Infrastructure.Mail;

namespace VoiceCloning.Tests;

public sealed class PurchaseLetterTests
{
    private static readonly DateTimeOffset Paid = new(2026, 12, 29, 12, 5, 0, TimeSpan.Zero);

    private static readonly MailOptions Options = new()
    {
        User = "resend", From = "noreply@example.com", Contact = "help@example.com", To = "owner@example.com",
        SiteUrl = "https://example.com/", SiteName = "Voices", Seller = "The Seller",
    };

    [Fact]
    public void The_letter_keeps_the_contract_and_the_agreement()
    {
        using var mail = PurchaseLetters.ComposePurchase(Order("ru", 1), Options);

        Assert.Equal("Ваша покупка: Studio", mail.Subject);
        Assert.Equal("noreply@example.com", mail.From!.Address);
        Assert.Equal("buyer@example.com", Assert.Single(mail.To).Address);
        Assert.Equal("help@example.com", Assert.Single(mail.ReplyToList).Address);
        foreach (var part in new[] { "2026-12-29 12:05 UTC", "700\u00a0000 в месяц", "39.99 EUR", "продлевается", "The exact words", "https://example.com/ru/account/subscriptions", "https://example.com/ru/refund", "The Seller" })
        {
            Assert.Contains(part, mail.Body);
        }
    }

    [Fact]
    public void A_single_purchase_does_not_renew_and_a_price_with_a_promo_code_is_not_guessed()
    {
        using var mail = PurchaseLetters.ComposePurchase(Order(null, 0, hasPromo: true), Options);

        Assert.DoesNotContain("renews", mail.Body);
        Assert.DoesNotContain("39.99", mail.Body);
        Assert.Contains("https://example.com/account/subscriptions", mail.Body);
    }

    [Fact]
    public void A_withdrawal_is_confirmed_with_its_time_and_the_seller_can_answer()
    {
        var order = Order("de", 1);
        order.Withdraw("Maria\r\nBcc: all@example.com", "maria@example.com", Paid.AddDays(1));
        using var mail = PurchaseLetters.ComposeWithdrawal(order, Options);
        using var notice = PurchaseLetters.ComposeNotice(order, Options);

        Assert.Equal("maria@example.com", Assert.Single(mail.To).Address);
        Assert.Contains("2026-12-30 12:05 UTC", mail.Body);
        Assert.Contains(order.Id.ToString(), mail.Body);
        Assert.Empty(mail.Bcc);
        Assert.Equal("owner@example.com", Assert.Single(notice.To).Address);
        Assert.Equal("maria@example.com", Assert.Single(notice.ReplyToList).Address);
    }

    [Theory]
    [InlineData("ar"), InlineData("ja"), InlineData("my"), InlineData("zh")]
    public void Every_language_has_all_the_words(string locale)
    {
        using MailMessage mail = PurchaseLetters.ComposePurchase(Order(locale, 1), Options), english = PurchaseLetters.ComposePurchase(Order("en", 1), Options);
        Assert.NotEqual(english.Subject, mail.Subject);
        Assert.DoesNotContain("\n:", mail.Body);
        Assert.Contains($"https://example.com/{locale}/terms", mail.Body);
    }

    private static PaymentOrder Order(string? locale, int months, bool hasPromo = false)
    {
        var order = new PaymentOrder(
            Guid.NewGuid(), "studio-month", 700_000, months, 39.99m, "EUR",
            new OrderConsent("2026-12-29", "The exact words", "buyer@example.com", locale, hasPromo), Paid);
        order.MarkPaid(Paid);
        return order;
    }
}
