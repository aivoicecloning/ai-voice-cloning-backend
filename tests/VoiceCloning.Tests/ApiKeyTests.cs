using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

public sealed class ApiKeyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<JsonNode> Issue(ApiClient browser, bool canCreate = false) =>
        await ApiClient.ReadAsync(await browser.Http.PostAsJsonAsync("api/keys", new { name = "My client", canCreate }));

    private HttpClient Connect(JsonNode key)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key["secret"]!.ToString());
        return client;
    }

    [Fact]
    public async Task A_key_cannot_manage_keys_or_open_a_browser_session_and_a_cookie_is_not_an_API_key()
    {
        var owner = new ApiClient(factory);
        await owner.StartSessionAsync();
        await ApiClient.AssertErrorAsync(await owner.Http.PostAsJsonAsync("api/keys", new { name = "Guest" }),
            401, "sign_in_required");
        await owner.SignInAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.Http.GetAsync("api/v1/voices")).StatusCode);
        var issued = await Issue(owner);
        using var client = Connect(issued);
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("api/session")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("api/keys")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync("api/session/account")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync("api/v1/speech", new { text = "No" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("api/v1/voices", null)).StatusCode);
        var access = await ApiClient.ReadAsync(await client.GetAsync("api/v1/access"));
        Assert.False(access["canCreate"]!.GetValue<bool>());
        var keys = await owner.Http.GetAsync("api/keys");
        Assert.True(keys.Headers.CacheControl!.NoStore);
        var list = (await ApiClient.ReadAsync(keys)).AsArray();
        var listed = Assert.Single(list)!;
        foreach (var field in new[] { "id", "name", "prefix", "canCreate" })
        {
            Assert.Equal(issued["key"]![field]!.ToString(), listed[field]!.ToString());
        }
        Assert.DoesNotContain(issued["secret"]!.ToString(), list.ToJsonString());
        Assert.DoesNotContain("digest", list.ToJsonString());

        var id = issued["key"]!["id"]!.ToString();
        var stranger = new ApiClient(factory);
        await stranger.SignInAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.DeleteAsync($"api/keys/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("api/v1/voices")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.DeleteAsync($"api/keys/{id}")).StatusCode);
        var revoked = await client.GetAsync("api/v1/access");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        Assert.Equal("Bearer", Assert.Single(revoked.Headers.WwwAuthenticate).Scheme);
    }

    [Fact]
    public async Task Key_and_UI_share_consent_billing_queue_and_audio_but_only_for_the_owner()
    {
        var owner = new ApiClient(factory);
        await owner.SignInWithTelegramAsync(1001);
        using var client = Connect(await Issue(owner, true));
        var other = new ApiClient(factory);
        await other.SignInAsync();
        using var outsider = Connect(await Issue(other, true));

        Task<HttpResponseMessage> Upload(bool consent) =>
            client.PostAsync("api/v1/voices", new MultipartFormDataContent
            {
                { new StringContent("Reading"), "name" },
                { new StringContent("en"), "language" },
                { new StringContent(consent.ToString()), "consentConfirmed" },
                { new ByteArrayContent(TestAudio.CreateWav(6)), "recording", "sample.wav" },
            });

        await ApiClient.AssertErrorAsync(await Upload(false), 400, "consent_required");
        var voice = await ApiClient.ReadAsync(await Upload(true));
        var voiceId = voice["id"]!.ToString();
        Assert.Contains(voiceId, await client.GetStringAsync("api/v1/voices?language=en"));
        Assert.DoesNotContain(voiceId, await outsider.GetStringAsync("api/v1/voices"));
        var order = new { voiceId, text = "Hello" };
        await ApiClient.AssertErrorAsync(await outsider.PostAsJsonAsync("api/v1/speech", order), 404, "not_found");
        var before = await owner.GetBalanceAsync();
        var result = await client.PostAsJsonAsync("api/v1/speech", new { voiceId, order.text, allowExternal = true });
        Assert.Equal(HttpStatusCode.Accepted, result.StatusCode);
        var id = (await ApiClient.ReadAsync(result))["id"]!.ToString();
        var path = $"api/v1/speech/{id}";
        Assert.EndsWith(path, result.Headers.Location!.ToString());
        await owner.WaitUntilFinishedAsync(id);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False((await db.SpeechJobs.FindAsync(Guid.Parse(id)))!.AllowExternal);
        Assert.Equal(before - 5, await owner.GetBalanceAsync());
        Assert.Equal("completed", (await ApiClient.ReadAsync(await client.GetAsync(path)))["status"]!.ToString());
        Assert.Equal("audio", await client.GetStringAsync($"{path}/audio"));
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"{path}/audio")).StatusCode);
        Assert.Equal(before - 5,
            (await ApiClient.ReadAsync(await client.GetAsync("api/v1/balance")))["balance"]!.GetValue<int>());
        var failed = await ApiClient.ReadAsync(await client.PostAsJsonAsync("api/v1/speech",
            new { voiceId, text = FakeVoiceGateway.FailingText }));
        await owner.WaitUntilFinishedAsync(failed["id"]!.ToString());
        Assert.Equal(before - 5, await owner.GetBalanceAsync());
    }

    [Fact]
    public async Task A_browser_signed_in_as_somebody_else_cannot_change_the_owner_of_a_key()
    {
        var first = new ApiClient(factory);
        var second = new ApiClient(factory);
        await first.SignInAsync();
        await second.SignInAsync();
        var firstVoice = await first.CreateVoiceAsync();
        var secondVoice = await second.CreateVoiceAsync();
        var issued = await Issue(second);
        first.Http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", issued["secret"]!.ToString());
        var viaApi = await first.Http.GetStringAsync("api/v1/voices");
        Assert.Contains(secondVoice, viaApi);
        Assert.DoesNotContain(firstVoice, viaApi);
        var viaSession = await first.Http.GetStringAsync("api/voices");
        Assert.Contains(firstVoice, viaSession);
        Assert.DoesNotContain(secondVoice, viaSession);
    }

    [Fact]
    public async Task Keys_are_limited_and_deleted_with_the_account()
    {
        var browser = new ApiClient(factory);
        await browser.SignInAsync();
        var issued = await Issue(browser);
        for (var i = 1; i < 10; i++)
        {
            await Issue(browser);
        }

        await ApiClient.AssertErrorAsync(await browser.Http.PostAsJsonAsync("api/keys", new { name = "Next" }),
            409, "api_key_limit");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.Parse(issued["key"]!["id"]!.ToString());
        var row = await db.ApiKeys.AsNoTracking().SingleAsync(k => k.Id == id);
        Assert.NotEqual(issued["secret"]!.ToString(), row.Digest);
        Assert.StartsWith(row.Prefix, issued["secret"]!.ToString());
        Assert.Equal(HttpStatusCode.NoContent, (await browser.Http.DeleteAsync("api/session/account")).StatusCode);
        using var client = Connect(issued);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("api/v1/access")).StatusCode);
        Assert.False(await db.ApiKeys.AnyAsync(k => k.UserId == row.UserId));
    }
}
