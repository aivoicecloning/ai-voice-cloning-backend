using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Tests;

public sealed class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const int GuestBonus = 500;
    private const int SignUpBonus = 3000;

    [Fact]
    public async Task Reading_the_session_does_not_create_an_account()
    {
        var response = await new ApiClient(factory).Http.GetAsync("api/session");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Guest_clones_a_voice_and_gets_translated_speech()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
        var voiceId = await client.CreateVoiceAsync();

        var created = await ApiClient.ReadAsync(await client.CreateSpeechAsync(voiceId, "Hello", "ru"));
        var job = await client.WaitUntilFinishedAsync(created["id"]!.GetValue<string>());

        Assert.Equal("completed", job["status"]!.GetValue<string>());
        Assert.Equal("ru:Hello", job["translatedText"]!.GetValue<string>());
        Assert.True(job["usedFallback"]!.GetValue<bool>());
        Assert.Equal("audio", await client.Http.GetStringAsync($"api/speech/{job["id"]}/audio"));
        Assert.Equal(GuestBonus - "Hello".Length, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Failed_speech_returns_the_tokens()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
        var voiceId = await client.CreateVoiceAsync();

        var created = await ApiClient.ReadAsync(
            await client.CreateSpeechAsync(voiceId, FakeVoiceGateway.FailingText));
        var job = await client.WaitUntilFinishedAsync(created["id"]!.GetValue<string>());

        Assert.Equal("failed", job["status"]!.GetValue<string>());
        Assert.Equal("generation_failed", job["errorCode"]!.GetValue<string>());
        Assert.Equal(GuestBonus, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Repeated_delivery_of_a_finished_job_changes_nothing()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
        var created = await ApiClient.ReadAsync(
            await client.CreateSpeechAsync(await client.CreateVoiceAsync(), "Hello"));
        var id = created["id"]!.GetValue<string>();
        await client.WaitUntilFinishedAsync(id);

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SpeechJobProcessor>().ProcessAsync(Guid.Parse(id), default);

        Assert.Equal(GuestBonus - "Hello".Length, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Parallel_requests_cannot_overspend()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
        var voiceId = await client.CreateVoiceAsync();
        var text = new string('a', 300);

        var responses = await Task.WhenAll(
            client.CreateSpeechAsync(voiceId, text), client.CreateSpeechAsync(voiceId, text));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Accepted);
        await ApiClient.AssertErrorAsync(
            responses.Single(r => r.StatusCode != HttpStatusCode.Accepted), 402, "insufficient_tokens");
        Assert.Equal(GuestBonus - text.Length, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Other_visitors_cannot_reach_a_voice_or_a_recording()
    {
        var owner = new ApiClient(factory);
        await owner.StartSessionAsync();
        var voiceId = await owner.CreateVoiceAsync();
        var created = await ApiClient.ReadAsync(await owner.CreateSpeechAsync(voiceId, "Secret"));
        var jobId = created["id"]!.GetValue<string>();
        await owner.WaitUntilFinishedAsync(jobId);

        var stranger = new ApiClient(factory);
        await stranger.StartSessionAsync();

        await ApiClient.AssertErrorAsync(await stranger.Http.GetAsync($"api/voices/{voiceId}/sample"), 404, "not_found");
        await ApiClient.AssertErrorAsync(await stranger.Http.DeleteAsync($"api/voices/{voiceId}"), 404, "not_found");
        await ApiClient.AssertErrorAsync(await stranger.Http.GetAsync($"api/speech/{jobId}/audio"), 404, "not_found");
        await ApiClient.AssertErrorAsync(await stranger.CreateSpeechAsync(voiceId, "Hi"), 404, "not_found");
        Assert.DoesNotContain(voiceId, await stranger.Http.GetStringAsync("api/voices"));
    }

    [Fact]
    public async Task Voice_requires_consent_length_and_real_audio()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
        var playlist = Encoding.ASCII.GetBytes("#EXTM3U\n#EXTINF:6,\nfile:///etc/passwd\n#EXT-X-ENDLIST\n");

        await ApiClient.AssertErrorAsync(
            await client.UploadVoiceAsync(TestAudio.CreateWav(6), consent: false), 400, "consent_required");
        await ApiClient.AssertErrorAsync(
            await client.UploadVoiceAsync(TestAudio.CreateWav(2)), 400, "sample_too_short");
        await ApiClient.AssertErrorAsync(await client.UploadVoiceAsync(playlist), 400, "audio_unreadable");
    }

    [Fact]
    public async Task Signing_in_keeps_guest_data_and_restores_the_account_elsewhere()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
        var voiceId = await client.CreateVoiceAsync();

        var session = await client.SignInAsync("maria");
        Assert.False(session["isGuest"]!.GetValue<bool>());
        Assert.Equal(GuestBonus + SignUpBonus, session["balance"]!.GetValue<int>());

        var otherDevice = new ApiClient(factory);
        await otherDevice.StartSessionAsync();
        var restored = await otherDevice.SignInAsync("maria");
        Assert.Equal(GuestBonus + SignUpBonus, restored["balance"]!.GetValue<int>());
        Assert.Contains(voiceId, await otherDevice.Http.GetStringAsync("api/voices"));

        await ApiClient.AssertErrorAsync(
            await client.Http.PostAsJsonAsync("api/session/google", new { idToken = "invalid" }), 401,
            "google_token_invalid");
    }

    [Fact]
    public async Task Paid_order_is_credited_once_and_only_to_its_owner()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
        var order = new { packageId = "start", returnPath = "/en/pricing" };
        await ApiClient.AssertErrorAsync(
            await client.Http.PostAsJsonAsync("api/billing/orders", order), 401, "sign_in_required");
        await client.SignInAsync("buyer");
        var checkout = await ApiClient.ReadAsync(await client.Http.PostAsJsonAsync("api/billing/orders", order));
        var confirmation = $"api/billing/orders/{checkout["orderId"]}/test-payment";
        var stranger = new ApiClient(factory);
        await stranger.StartSessionAsync();

        await ApiClient.AssertErrorAsync(await stranger.Http.PostAsync(confirmation, null), 404, "not_found");
        await client.Http.PostAsync(confirmation, null);
        await client.Http.PostAsync(confirmation, null);

        Assert.Equal(GuestBonus + SignUpBonus + 50_000, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Deleting_the_account_removes_everything()
    {
        var client = new ApiClient(factory);
        await client.StartSessionAsync();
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
        await scope.ServiceProvider.GetRequiredService<GuestRetention>().RunAsync(default);

        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("api/session")).StatusCode);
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
}
