using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Support;
using VoiceCloning.Domain.Support;
using VoiceCloning.Infrastructure.Mail;

namespace VoiceCloning.Tests;

public sealed class SupportNotifierTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_support_is_told_once_and_again_after_a_failure()
    {
        var mailer = new FakeMailer();
        await using var host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ISupportMailer>(mailer)));
        var person = new ApiClient(host);
        await person.SignInAsync();
        using var form = new MultipartFormDataContent { { new StringContent("Payment"), "subject" }, { new StringContent("Help"), "message" } };
        (await person.Http.PostAsync("api/support", form)).EnsureSuccessStatusCode();

        await RunAsync(host);
        Assert.Empty(mailer.Sent);

        mailer.IsReady = true;
        mailer.IsBroken = true;
        await Assert.ThrowsAsync<IOException>(() => RunAsync(host));

        mailer.IsBroken = false;
        await RunAsync(host);
        await RunAsync(host);
        Assert.Equal("Payment", Assert.Single(mailer.Sent).Subject);
    }

    [Fact]
    public void The_letter_is_answered_to_the_person_and_keeps_its_headers()
    {
        var message = new SupportMessage(
            Guid.NewGuid(), Guid.NewGuid(), "maria@example.com", "Оплата\r\nBcc: all@example.com", "Не прошла", ["a.png"], DateTimeOffset.UtcNow);
        using var mail = SmtpSupportMailer.Compose(message, new() { User = "box@example.com", SiteUrl = "https://example.com/" });

        Assert.Equal("[Support] Оплата  Bcc: all@example.com", mail.Subject);
        Assert.Equal("maria@example.com", Assert.Single(mail.ReplyToList).Address);
        Assert.Equal("box@example.com", Assert.Single(mail.To).Address);
        Assert.Empty(mail.Bcc);
        Assert.Equal("Не прошла\n\n--\nmaria@example.com\nImages: 1\nhttps://example.com/admin", mail.Body);
    }

    private static async Task RunAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISupportNotifier>().RunAsync(default);
    }

    private sealed class FakeMailer : ISupportMailer
    {
        public List<SupportMessage> Sent { get; } = [];
        public bool IsReady { get; set; }
        public bool IsBroken { get; set; }

        public Task SendAsync(SupportMessage message, CancellationToken ct)
        {
            if (IsBroken) throw new IOException("The mailbox does not answer");
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
