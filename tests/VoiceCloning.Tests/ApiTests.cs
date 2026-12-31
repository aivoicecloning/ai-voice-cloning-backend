using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

public sealed class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const int SignUpBonus = 3000;

    [Fact]
    public async Task Reading_the_session_does_not_create_an_account()
    {
        var response = await new ApiClient(factory).Http.GetAsync("api/session");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Signed_in_user_clones_a_voice_and_gets_translated_speech()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();

        var created = await ApiClient.ReadAsync(await client.CreateSpeechAsync(voiceId, "Hello", "ru"));
        var job = await client.WaitUntilFinishedAsync(created["id"]!.GetValue<string>());

        Assert.Equal("completed", job["status"]!.GetValue<string>());
        Assert.Equal("ru:Hello", job["translatedText"]!.GetValue<string>());
        Assert.True(job["usedFallback"]!.GetValue<bool>());
        Assert.Equal("audio", await client.Http.GetStringAsync($"api/speech/{job["id"]}/audio"));
        Assert.Equal(SignUpBonus - "Hello".Length, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Every_recording_gets_its_own_seed_unless_one_is_given()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();

        var first = await OrderAsync(null);
        var second = await OrderAsync(null);
        var repeated = await OrderAsync(first);

        Assert.NotEqual(first, second);
        Assert.Equal(first, repeated);
        Assert.Equal(2, factory.Gateway.Seeds.Count(seed => seed == first));
        var refused = await client.Http.PostAsJsonAsync("api/speech", new { voiceId, text = "Hello", seed = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        async Task<int> OrderAsync(int? seed)
        {
            var response = await client.Http.PostAsJsonAsync("api/speech", new { voiceId, text = "Hello", seed });
            var created = await ApiClient.ReadAsync(response);
            var job = await client.WaitUntilFinishedAsync(created["id"]!.GetValue<string>());
            return job["seed"]!.GetValue<int>();
        }
    }

    [Theory]
    [InlineData("Привет", "en:Привет")]
    [InlineData("Hello", null)]
    public async Task Voice_speaks_its_own_language_unless_another_is_chosen(string text, string? translation)
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();

        var created = await ApiClient.ReadAsync(await client.CreateSpeechAsync(await client.CreateVoiceAsync(), text));
        var job = await client.WaitUntilFinishedAsync(created["id"]!.GetValue<string>());

        Assert.Equal("completed", job["status"]!.GetValue<string>());
        Assert.Equal("en", job["language"]!.GetValue<string>());
        Assert.Equal(translation, job["translatedText"]?.GetValue<string>());
    }

    [Fact]
    public async Task Language_without_a_translator_is_not_offered_and_costs_nothing()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();

        var response = await client.CreateSpeechAsync(voiceId, "Hello", "km");

        await ApiClient.AssertErrorAsync(response, 400, "language_unsupported");
        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());
        Assert.Equal(["en", "km", "ru"], (await client.Http.GetFromJsonAsync<string[]>("api/languages"))!);
        Assert.Equal(["en", "ru"], (await client.Http.GetFromJsonAsync<string[]>("api/languages/translation"))!);
    }

    [Fact]
    public async Task Failed_speech_returns_the_tokens()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();

        var created = await ApiClient.ReadAsync(
            await client.CreateSpeechAsync(voiceId, FakeVoiceGateway.FailingText));
        var job = await client.WaitUntilFinishedAsync(created["id"]!.GetValue<string>());

        Assert.Equal("failed", job["status"]!.GetValue<string>());
        Assert.Equal("generation_failed", job["errorCode"]!.GetValue<string>());
        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Repeated_delivery_of_a_finished_job_changes_nothing()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var created = await ApiClient.ReadAsync(
            await client.CreateSpeechAsync(await client.CreateVoiceAsync(), "Hello"));
        var id = created["id"]!.GetValue<string>();
        await client.WaitUntilFinishedAsync(id);

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISpeechJobProcessor>().ProcessAsync(Guid.Parse(id), default);

        Assert.Equal(SignUpBonus - "Hello".Length, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Parallel_requests_cannot_overspend()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();
        var text = new string('a', 2000);

        var responses = await Task.WhenAll(
            client.CreateSpeechAsync(voiceId, text), client.CreateSpeechAsync(voiceId, text));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Accepted);
        await ApiClient.AssertErrorAsync(
            responses.Single(r => r.StatusCode != HttpStatusCode.Accepted), 402, "insufficient_tokens");
        Assert.Equal(SignUpBonus - text.Length, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Browser_keeps_audio_but_not_for_another_person_and_not_an_error()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();
        var created = await ApiClient.ReadAsync(await client.CreateSpeechAsync(voiceId, "Hello"));
        var jobId = created["id"]!.GetValue<string>();
        await client.WaitUntilFinishedAsync(jobId);

        foreach (var path in (string[])[$"api/speech/{jobId}/audio", $"api/voices/{voiceId}/sample"])
        {
            var audio = await client.Http.GetAsync(path);
            Assert.True(audio.Headers.CacheControl is { Private: true, MaxAge.TotalHours: 24 });
            Assert.Equal(["Cookie"], audio.Headers.Vary);

            var again = new HttpRequestMessage(HttpMethod.Get, path) { Headers = { IfNoneMatch = { audio.Headers.ETag! } } };
            Assert.Equal(HttpStatusCode.NotModified, (await client.Http.SendAsync(again)).StatusCode);

            var refusal = await new ApiClient(factory).Http.GetAsync(path);
            Assert.False(refusal.IsSuccessStatusCode);
            Assert.True(refusal.Headers.CacheControl?.NoStore);
        }
    }

    [Fact]
    public async Task Other_visitors_cannot_reach_a_voice_or_a_recording()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();
        var voiceId = await owner.CreateVoiceAsync();
        var created = await ApiClient.ReadAsync(await owner.CreateSpeechAsync(voiceId, "Secret"));
        var jobId = created["id"]!.GetValue<string>();
        await owner.WaitUntilFinishedAsync(jobId);

        var stranger = new ApiClient(factory);
        await stranger.SignInAsync();

        await ApiClient.AssertErrorAsync(await stranger.Http.GetAsync($"api/voices/{voiceId}/sample"), 404, "not_found");
        await ApiClient.AssertErrorAsync(await stranger.Http.DeleteAsync($"api/voices/{voiceId}"), 404, "not_found");
        await ApiClient.AssertErrorAsync(await stranger.Http.GetAsync($"api/speech/{jobId}/audio"), 404, "not_found");
        await ApiClient.AssertErrorAsync(await stranger.CreateSpeechAsync(voiceId, "Hi"), 404, "not_found");
        Assert.DoesNotContain(voiceId, await stranger.Http.GetStringAsync("api/voices"));
    }

    [Fact]
    public async Task Voice_requires_signing_in()
    {
        var client = new ApiClient(factory);
        var recording = TestAudio.CreateWav(6);
        await ApiClient.AssertErrorAsync(await client.UploadVoiceAsync(recording), 401, "sign_in_required");
        await client.StartSessionAsync();
        await ApiClient.AssertErrorAsync(await client.UploadVoiceAsync(recording), 401, "sign_in_required");

        await client.SignInAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.UploadVoiceAsync(recording)).StatusCode);
    }

    /// <summary>Guests could save voices before 29 December 2026, and some of these voices are still there.</summary>
    private async Task<string> CreateGuestVoiceAsync(ApiClient guest)
    {
        var session = await guest.StartSessionAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var voice = await scope.ServiceProvider.GetRequiredService<IVoiceCreator>().CreateAsync(
            new CreateVoiceCommand(
                session["accountId"]!.GetValue<Guid>(), "My voice", "en", new MemoryStream(TestAudio.CreateWav(6)),
                Transcript: null, ConsentConfirmed: true),
            default);
        return voice.Id.ToString();
    }

    [Fact]
    public async Task Voice_requires_consent_length_and_real_audio()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var playlist = Encoding.ASCII.GetBytes("#EXTM3U\n#EXTINF:6,\nfile:///etc/passwd\n#EXT-X-ENDLIST\n");

        await ApiClient.AssertErrorAsync(
            await client.UploadVoiceAsync(TestAudio.CreateWav(6), consent: false), 400, "consent_required");
        await ApiClient.AssertErrorAsync(
            await client.UploadVoiceAsync(TestAudio.CreateWav(2)), 400, "sample_too_short");
        await ApiClient.AssertErrorAsync(await client.UploadVoiceAsync(playlist), 400, "audio_unreadable");
    }

    [Fact]
    public async Task Speech_requires_signing_in()
    {
        var client = new ApiClient(factory);
        await ApiClient.AssertErrorAsync(
            await client.CreateSpeechAsync(Guid.NewGuid().ToString(), "Hello"), 401, "sign_in_required");

        var guest = await client.StartSessionAsync();
        Assert.Equal(0, guest["balance"]!.GetValue<int>());
        var voiceId = await CreateGuestVoiceAsync(client);
        await ApiClient.AssertErrorAsync(await client.CreateSpeechAsync(voiceId, "Hello"), 401, "sign_in_required");

        await client.SignInAsync();
        Assert.Equal(HttpStatusCode.Accepted, (await client.CreateSpeechAsync(voiceId, "Hello")).StatusCode);
    }

    [Fact]
    public async Task Voices_saved_before_signing_in_join_the_account()
    {
        var client = new ApiClient(factory);
        var firstVoiceId = await CreateGuestVoiceAsync(client);
        var session = await client.SignInAsync("maria");
        Assert.False(session["isGuest"]!.GetValue<bool>());
        Assert.Equal(SignUpBonus, session["balance"]!.GetValue<int>());

        var otherDevice = new ApiClient(factory);
        var secondVoiceId = await CreateGuestVoiceAsync(otherDevice);
        var restored = await otherDevice.SignInAsync("maria");

        Assert.Equal(SignUpBonus, restored["balance"]!.GetValue<int>());
        var voices = await otherDevice.Http.GetStringAsync("api/voices");
        Assert.Contains(firstVoiceId, voices);
        Assert.Contains(secondVoiceId, voices);
        Assert.Equal(
            HttpStatusCode.Accepted, (await otherDevice.CreateSpeechAsync(secondVoiceId, "Hello")).StatusCode);
    }

    [Fact]
    public async Task Signing_in_to_another_account_moves_nothing()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();

        await client.SignInAsync("maria");

        Assert.DoesNotContain(voiceId, await client.Http.GetStringAsync("api/voices"));
    }

    [Theory]
    [InlineData("{\"idToken\":\"invalid\"}")]
    [InlineData("{\"accessToken\":\"invalid\"}")]
    [InlineData("{}")]
    public async Task Invalid_google_token_is_rejected(string request) =>
        await ApiClient.AssertErrorAsync(
            await new ApiClient(factory).Http.PostAsync(
                "api/session/google", new StringContent(request, Encoding.UTF8, "application/json")),
            401, "google_token_invalid");

    [Fact]
    public async Task Both_kinds_of_google_tokens_open_the_same_account()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync("olga");
        var voiceId = await client.CreateVoiceAsync();

        var otherDevice = new ApiClient(factory);
        var response = await otherDevice.Http.PostAsJsonAsync("api/session/google", new { accessToken = "olga" });

        Assert.Equal("olga@example.com", (await ApiClient.ReadAsync(response))["email"]!.GetValue<string>());
        Assert.Contains(voiceId, await otherDevice.Http.GetStringAsync("api/voices"));
    }

    [Fact]
    public async Task Telegram_account_keeps_the_voices_of_the_guest_and_gets_the_bonus_once()
    {
        var client = new ApiClient(factory);
        var firstVoiceId = await CreateGuestVoiceAsync(client);
        var session = await client.SignInWithTelegramAsync(7_000_000_001);
        Assert.False(session["isGuest"]!.GetValue<bool>());
        Assert.Null(session["email"]);
        Assert.Equal("Person 7000000001", session["displayName"]!.GetValue<string>());
        Assert.Equal(SignUpBonus, session["balance"]!.GetValue<int>());

        var otherDevice = new ApiClient(factory);
        var secondVoiceId = await CreateGuestVoiceAsync(otherDevice);
        var restored = await otherDevice.SignInWithTelegramAsync(7_000_000_001);

        Assert.Equal(SignUpBonus, restored["balance"]!.GetValue<int>());
        var voices = await otherDevice.Http.GetStringAsync("api/voices");
        Assert.Contains(firstVoiceId, voices);
        Assert.Contains(secondVoiceId, voices);
        Assert.Equal(
            HttpStatusCode.Accepted, (await otherDevice.CreateSpeechAsync(secondVoiceId, "Hello")).StatusCode);
    }

    [Fact]
    public async Task New_visitor_signs_in_with_telegram_without_a_guest_session()
    {
        var session = await new ApiClient(factory).SignInWithTelegramAsync(1001);

        Assert.False(session["isGuest"]!.GetValue<bool>());
        Assert.Equal(SignUpBonus, session["balance"]!.GetValue<int>());
    }

    [Fact]
    public async Task Google_and_telegram_give_separate_accounts()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();

        var session = await client.SignInWithTelegramAsync(1002);

        Assert.Null(session["email"]);
        Assert.Equal(SignUpBonus, session["balance"]!.GetValue<int>());
        Assert.DoesNotContain(voiceId, await client.Http.GetStringAsync("api/voices"));
    }

    [Fact]
    public async Task Invalid_telegram_token_is_rejected() =>
        await ApiClient.AssertErrorAsync(
            await new ApiClient(factory).Http.PostAsJsonAsync("api/session/telegram", new { idToken = "invalid" }), 401,
            "telegram_token_invalid");

    [Theory]
    [InlineData("google", "2001")]
    [InlineData("telegram", "2002")]
    public async Task Bonus_missed_by_an_interrupted_sign_in_is_granted_once_at_the_next_one(
        string provider, string account)
    {
        var client = new ApiClient(factory);
        await SignInAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
                .SingleAsync(u => u.GoogleSubject == account || u.TelegramId.ToString() == account);
            await scope.ServiceProvider.GetRequiredService<IWalletRepository>().DeleteAsync(user.Id, default);
        }

        Assert.Equal(0, await client.GetBalanceAsync());
        Assert.Equal(SignUpBonus, await SignInAsync());
        Assert.Equal(SignUpBonus, await SignInAsync());

        await client.CreateSpeechAsync(await client.CreateVoiceAsync(), "Hello");
        Assert.Equal(SignUpBonus - "Hello".Length, await SignInAsync());

        async Task<int> SignInAsync()
        {
            var response = await client.Http.PostAsJsonAsync($"api/session/{provider}", new { idToken = account });
            return (await ApiClient.ReadAsync(response))["balance"]!.GetValue<int>();
        }
    }

    [Fact]
    public async Task Paid_order_is_credited_once_and_only_to_its_owner()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
        var order = new { packageId = "payg", returnPath = "/en/pricing", termsVersion = "2026-12-29" };
        await ApiClient.AssertErrorAsync(
            await client.Http.PostAsJsonAsync("api/billing/orders", order), 401, "sign_in_required");
        await client.SignInAsync("buyer");
        var checkout = await ApiClient.ReadAsync(await client.Http.PostAsJsonAsync("api/billing/orders", order));
        var confirmation = $"api/billing/orders/{checkout["orderId"]}/test-payment";
        var stranger = new ApiClient(factory);
        await stranger.SignInAsync();

        await ApiClient.AssertErrorAsync(await stranger.Http.PostAsync(confirmation, null), 404, "not_found");
        await client.Http.PostAsync(confirmation, null);
        await client.Http.PostAsync(confirmation, null);

        Assert.Equal(SignUpBonus + 1_000_000, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Deleting_the_account_removes_everything()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await client.Http.DeleteAsync("api/session/account")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.Http.GetAsync("api/session")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.Http.GetAsync($"api/voices/{voiceId}/sample")).StatusCode);
    }

    [Fact]
    public async Task Fresh_guests_survive_the_retention_pass()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IGuestRetention>().RunAsync(default);

        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("api/session")).StatusCode);
    }

    [Fact]
    public async Task Retention_pass_deletes_old_guests_but_not_accounts()
    {
        var guest = new ApiClient(factory);
        await guest.StartSessionAsync();
        var googleUser = new ApiClient(factory);
        await googleUser.SignInAsync();
        var telegramUser = new ApiClient(factory);
        await telegramUser.SignInWithTelegramAsync(1003);
        var voiceId = await telegramUser.CreateVoiceAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var retention = ActivatorUtilities.CreateInstance<GuestRetention>(
            scope.ServiceProvider, Options.Create(new RetentionOptions { GuestDays = 0 }));
        await retention.RunAsync(default);

        Assert.Equal(HttpStatusCode.NoContent, (await guest.Http.GetAsync("api/session")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await googleUser.Http.GetAsync("api/session")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await telegramUser.Http.GetAsync($"api/voices/{voiceId}/sample")).StatusCode);
    }

    [Fact]
    public async Task Guest_who_signs_in_during_the_retention_pass_keeps_the_account_and_the_voices()
    {
        var client = new ApiClient(factory);
        var voiceId = await CreateGuestVoiceAsync(client);

        await using var scope = factory.Services.CreateAsyncScope();
        var users = new InterruptedUserRepository(
            scope.ServiceProvider.GetRequiredService<IUserRepository>(), () => client.SignInWithTelegramAsync(1004));
        var retention = ActivatorUtilities.CreateInstance<GuestRetention>(
            scope.ServiceProvider, users, Options.Create(new RetentionOptions { GuestDays = 0 }));
        await retention.RunAsync(default);

        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync($"api/voices/{voiceId}/sample")).StatusCode);
    }

    /// <summary>Does something after the old guests are selected, while they are still tracked as guests.</summary>
    private sealed class InterruptedUserRepository(IUserRepository inner, Func<Task> interrupt) : IUserRepository
    {
        public async Task<IReadOnlyList<Guid>> FindGuestsCreatedBeforeAsync(
            DateTimeOffset moment, int limit, CancellationToken ct)
        {
            var guests = await inner.FindGuestsCreatedBeforeAsync(moment, limit, ct);
            foreach (var id in guests)
            {
                await inner.FindAsync(id, ct);
            }

            await interrupt();
            return guests;
        }

        public Task<User?> FindAsync(Guid id, CancellationToken ct) => inner.FindAsync(id, ct);
        public Task<User?> FindByGoogleSubjectAsync(string subject, CancellationToken ct) =>
            inner.FindByGoogleSubjectAsync(subject, ct);
        public Task<User?> FindByTelegramIdAsync(long telegramId, CancellationToken ct) =>
            inner.FindByTelegramIdAsync(telegramId, ct);
        public Task<bool> IsGuestAsync(Guid id, CancellationToken ct) => inner.IsGuestAsync(id, ct);
        public void Add(User user) => inner.Add(user);
        public Task DeleteAsync(Guid id, CancellationToken ct) => inner.DeleteAsync(id, ct);
    }

    [Fact]
    public async Task Analytics_accepts_events_but_shows_the_summary_only_to_admins()
    {
        var client = new ApiClient(factory);
        var pageView = new { name = "page_view", path = "/en", locale = "en", visitorId = Guid.NewGuid() };

        Assert.Equal(
            HttpStatusCode.NoContent, (await client.Http.PostAsJsonAsync("api/analytics/events", pageView)).StatusCode);
        await ApiClient.AssertErrorAsync(
            await client.Http.PostAsJsonAsync("api/analytics/events", pageView with { name = "DROP TABLE" }), 400,
            "event_invalid");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Http.GetAsync("api/analytics/summary")).StatusCode);

        await client.SignInAsync("visitor");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.Http.GetAsync("api/analytics/summary")).StatusCode);
        await client.SignInAsync("admin");
        var summary = await ApiClient.ReadAsync(await client.Http.GetAsync("api/analytics/summary"));
        Assert.Equal("/en", summary["pages"]![0]!["name"]!.GetValue<string>());
        Assert.Equal(1, summary["days"]![0]!["visitors"]!.GetValue<int>());
    }

    [Fact]
    public async Task Without_a_bucket_nobody_can_train_a_voice()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync("admin");
        var voiceId = await client.CreateVoiceAsync();
        var state = await ApiClient.ReadAsync(await client.Http.GetAsync($"api/voices/{voiceId}/training"));
        Assert.False(state["isAllowed"]!.GetValue<bool>());
        await ApiClient.AssertErrorAsync(
            await VoiceTrainingTests.TrainAsync(client, voiceId), 503, "training_unavailable");
    }
}
