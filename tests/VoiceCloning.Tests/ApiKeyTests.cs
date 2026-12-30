using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

public sealed class ApiKeyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<JsonNode> Issue(
        ApiClient browser, bool canCreate = false, bool canReadLibrary = false, bool canManage = false,
        long? tokenLimit = null, string? webhookUrl = null) =>
        await ApiClient.ReadAsync(await browser.Http.PostAsJsonAsync("api/keys", new
        {
            name = "My client", canCreate, canReadLibrary, canManage, tokenLimit, webhookUrl,
        }));

    private static Task<HttpResponseMessage> UploadVoiceAsync(HttpClient client) =>
        client.PostAsync("api/v1/voices", new MultipartFormDataContent
        {
            { new StringContent("Reading"), "name" },
            { new StringContent("en"), "language" },
            { new StringContent("true"), "consentConfirmed" },
            { new ByteArrayContent(TestAudio.CreateWav(6)), "recording", "sample.wav" },
        });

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

    [Fact]
    public async Task Token_limits_are_enforced_and_refunds_open_them_again()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();

        using var limited = Connect(await Issue(owner, canCreate: true, tokenLimit: 5));
        var voice = await ApiClient.ReadAsync(await UploadVoiceAsync(limited));
        var voiceId = voice["id"]!.ToString();
        var first = await ApiClient.ReadAsync(await limited.PostAsJsonAsync("api/v1/speech", new { voiceId, text = "Hello" }));
        await owner.WaitUntilFinishedAsync(first["id"]!.ToString());
        await ApiClient.AssertErrorAsync(await limited.PostAsJsonAsync("api/v1/speech", new { voiceId, text = "Hello" }),
            402, "api_key_token_limit");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var key = await db.ApiKeys.AsNoTracking().SingleAsync(k => k.UserId != Guid.Empty && k.TokenLimit == 5);
        Assert.Equal((5, 0, 1), ((int)key.TokensSpent, (int)key.TokensRefunded, (int)key.Orders));

        var cost = FakeVoiceGateway.FailingText.Length;
        using var refundable = Connect(await Issue(owner, canCreate: true, tokenLimit: cost));
        var failed = await ApiClient.ReadAsync(await refundable.PostAsJsonAsync("api/v1/speech",
            new { voiceId, text = FakeVoiceGateway.FailingText }));
        await owner.WaitUntilFinishedAsync(failed["id"]!.ToString());
        var refundedKey = await db.ApiKeys.AsNoTracking().SingleAsync(k => k.TokenLimit == cost);
        Assert.Equal((cost, cost, 1), ((int)refundedKey.TokensSpent, (int)refundedKey.TokensRefunded, (int)refundedKey.Orders));

        var again = await refundable.PostAsJsonAsync("api/v1/speech", new { voiceId, text = FakeVoiceGateway.FailingText });
        Assert.Equal(HttpStatusCode.Accepted, again.StatusCode);
    }

    [Fact]
    public async Task Webhooks_are_written_with_the_job_and_delivered_by_the_worker_pass()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();
        foreach (var address in new[]
        {
            "http://hooks.example.com/voice", "https://localhost/voice", "https://127.0.0.1/voice",
            "https://hooks.example.com:444/voice", "https://user@hooks.example.com/voice",
            "https://hooks.example.com/voice?token=secret", "https://hooks.example.com/voice#fragment",
        })
        {
            await ApiClient.AssertErrorAsync(await owner.Http.PostAsJsonAsync("api/keys",
                new { name = "Bad", canCreate = true, webhookUrl = address }), 400, "webhook_invalid");
        }

        var issued = await Issue(owner, canCreate: true, webhookUrl: "https://hooks.example.com/voice");
        Assert.Equal(64, issued["webhookSecret"]!.ToString().Length);
        Assert.NotEqual(issued["secret"]!.ToString(), issued["webhookSecret"]!.ToString());
        using var client = Connect(issued);
        var voice = await ApiClient.ReadAsync(await UploadVoiceAsync(client));
        var job = await ApiClient.ReadAsync(await client.PostAsJsonAsync("api/v1/speech",
            new { voiceId = voice["id"]!.ToString(), text = "Hello" }));
        var jobId = job["id"]!.ToString();
        await owner.WaitUntilFinishedAsync(jobId);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var delivery = await db.WebhookDeliveries.AsNoTracking().SingleAsync(d => d.EventType == WebhookEvents.SpeechCompleted);
            Assert.Equal(WebhookDeliveryStatus.Queued, delivery.Status);
            Assert.Contains(jobId, delivery.Payload);
            Assert.Contains(delivery.Id.ToString(), delivery.Payload);

            await scope.ServiceProvider.GetRequiredService<IWebhookDeliveryPass>().RunAsync(default);
            var call = Assert.Single(factory.Webhooks.Sent);
            Assert.Equal((delivery.Id, delivery.EventType, delivery.Payload), (call.DeliveryId, call.EventType, call.Payload));
            var sent = await db.WebhookDeliveries.AsNoTracking().SingleAsync(d => d.Id == delivery.Id);
            Assert.Equal((WebhookDeliveryStatus.Delivered, 1), (sent.Status, sent.Attempts));
        }
    }

    [Fact]
    public async Task Library_and_manage_permissions_have_distinct_write_power()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();
        var voiceId = await owner.CreateVoiceAsync();
        var ordered = await ApiClient.ReadAsync(await owner.CreateSpeechAsync(voiceId, "A library test"));
        var jobId = ordered["id"]!.ToString();
        await owner.WaitUntilFinishedAsync(jobId);

        using var basic = Connect(await Issue(owner, canCreate: true));
        Assert.Equal(HttpStatusCode.Forbidden, (await basic.GetAsync("api/v1/speech")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await basic.GetAsync($"api/v1/speech/{jobId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await basic.PutAsJsonAsync($"api/v1/speech/{jobId}/name", new { name = "No" })).StatusCode);

        using var reader = Connect(await Issue(owner, canReadLibrary: true));
        Assert.Contains(jobId, await reader.GetStringAsync("api/v1/speech"));
        Assert.Equal("completed", (await ApiClient.ReadAsync(await reader.GetAsync($"api/v1/speech/{jobId}")))["status"]!.ToString());
        Assert.Equal("audio", await reader.GetStringAsync($"api/v1/speech/{jobId}/audio"));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await reader.PutAsJsonAsync($"api/v1/speech/{jobId}/name", new { name = "No" })).StatusCode);

        using var manager = Connect(await Issue(owner, canManage: true));
        var access = await ApiClient.ReadAsync(await manager.GetAsync("api/v1/access"));
        Assert.True(access["canReadLibrary"]!.GetValue<bool>());
        Assert.True(access["canManage"]!.GetValue<bool>());
        Assert.Contains(jobId, await manager.GetStringAsync("api/v1/speech"));
        var renamed = await ApiClient.ReadAsync(await manager.PutAsJsonAsync($"api/v1/speech/{jobId}/name", new { name = "Renamed" }));
        Assert.Equal("Renamed", renamed["name"]!.ToString());
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"api/v1/speech/{jobId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync($"api/v1/speech/{jobId}")).StatusCode);
    }


    [Fact]
    public async Task Voicing_saved_texts_needs_library_and_checks_the_key_limit_before_starting()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();
        var project = await ApiClient.ReadAsync(await owner.Http.PostAsJsonAsync("api/projects", new { name = "Batch" }));
        var projectId = project["id"]!.ToString();
        var text = await ApiClient.ReadAsync(await owner.Http.PostAsJsonAsync(
            $"api/projects/{projectId}/texts", new { text = "A saved batch text" }));
        var textId = text["id"]!.ToString();
        var voiceId = await owner.CreateVoiceAsync();
        object order = new { textIds = new[] { textId }, voiceId, allowExternal = false };

        using var creator = Connect(await Issue(owner, canCreate: true));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await creator.PostAsJsonAsync($"api/v1/projects/{projectId}/texts/voice", order)).StatusCode);
        await ApiClient.AssertErrorAsync(await creator.PostAsJsonAsync("api/v1/speech",
            new { voiceId, text = "Changed through a saved text", textId }), 403, "library_scope_required");
        using var reader = Connect(await Issue(owner, canReadLibrary: true));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await reader.PostAsJsonAsync($"api/v1/projects/{projectId}/texts/voice", order)).StatusCode);

        using var limited = Connect(await Issue(owner, canCreate: true, canReadLibrary: true, tokenLimit: 2));
        await ApiClient.AssertErrorAsync(
            await limited.PostAsJsonAsync($"api/v1/projects/{projectId}/texts/voice", order), 402, "api_key_token_limit");
        Assert.Empty((await ApiClient.ReadAsync(await limited.GetAsync("api/v1/speech")))["items"]!.AsArray());

        using var allowed = Connect(await Issue(owner, canCreate: true, canReadLibrary: true));
        var jobs = await ApiClient.ReadAsync(await allowed.PostAsJsonAsync($"api/v1/projects/{projectId}/texts/voice", order));
        Assert.Single(jobs.AsArray());
    }

    [Fact]
    public async Task Only_the_account_of_the_owner_allows_external_services_for_orders_with_a_key()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();
        var project = await ApiClient.ReadAsync(await owner.Http.PostAsJsonAsync("api/projects", new { name = "Consent" }));
        var texts = $"projects/{project["id"]}/texts";
        var voiceId = await owner.CreateVoiceAsync();
        using var client = Connect(await Issue(owner, canCreate: true, canReadLibrary: true));

        async Task<bool[]> OrderAsync(string words, bool asked)
        {
            var saved = await ApiClient.ReadAsync(await owner.Http.PostAsJsonAsync($"api/{texts}", new { text = $"Saved {words}" }));
            var single = await ApiClient.ReadAsync(await client.PostAsJsonAsync(
                "api/v1/speech", new { voiceId, text = words, allowExternal = asked }));
            var batch = await ApiClient.ReadAsync(await client.PostAsJsonAsync(
                $"api/v1/{texts}/voice", new { textIds = new[] { saved["id"]!.ToString() }, voiceId, allowExternal = asked }));
            var answers = new List<bool>();
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            foreach (var id in new[] { single["id"]!.ToString(), batch[0]!["id"]!.ToString() })
            {
                await owner.WaitUntilFinishedAsync(id);
                answers.Add((await db.SpeechJobs.FindAsync(Guid.Parse(id)))!.AllowExternal);
            }

            return [.. answers];
        }

        Assert.Equal(new[] { false, false }, await OrderAsync("First", asked: true));
        (await owner.Http.PutAsJsonAsync("api/session/external-consent", new { isAllowed = true })).EnsureSuccessStatusCode();
        Assert.Equal(new[] { true, true }, await OrderAsync("Second", asked: false));
        (await owner.Http.PutAsJsonAsync("api/session/external-consent", new { isAllowed = false })).EnsureSuccessStatusCode();
        Assert.Equal(new[] { false, false }, await OrderAsync("Third", asked: true));
    }


    [Fact]
    public async Task Concurrent_charges_cannot_pass_the_token_limit_together()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();
        var issued = await Issue(owner, canCreate: true, tokenLimit: 10);
        var keyId = Guid.Parse(issued["key"]!["id"]!.ToString());
        Guid userId;
        await using (var lookup = factory.Services.CreateAsyncScope())
        {
            var db = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
            userId = (await db.ApiKeys.AsNoTracking().SingleAsync(k => k.Id == keyId)).UserId;
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var wallet = scope.ServiceProvider.GetRequiredService<ISpeechBilling>();
            return await wallet.ChargeAsync(userId, Guid.NewGuid(), 1, keyId, default);
        }));

        Assert.Equal(10, results.Count(result => result == LedgerResult.Applied));
        Assert.Equal(10, results.Count(result => result == LedgerResult.KeyLimitExceeded));
        await using var verify = factory.Services.CreateAsyncScope();
        var key = await verify.ServiceProvider.GetRequiredService<AppDbContext>().ApiKeys.AsNoTracking()
            .SingleAsync(k => k.Id == keyId);
        Assert.Equal((10, 0, 10), ((int)key.TokensSpent, (int)key.TokensRefunded, (int)key.Orders));
    }


    [Fact]
    public async Task Failed_webhook_attempts_are_retried_and_can_then_be_delivered()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();
        var issued = await Issue(owner, canCreate: true, webhookUrl: "https://hooks.example.com/retry");
        var keyId = Guid.Parse(issued["key"]!["id"]!.ToString());
        using var client = Connect(issued);
        var voice = await ApiClient.ReadAsync(await UploadVoiceAsync(client));
        var job = await ApiClient.ReadAsync(await client.PostAsJsonAsync("api/v1/speech",
            new { voiceId = voice["id"]!.ToString(), text = "Hello" }));
        await owner.WaitUntilFinishedAsync(job["id"]!.ToString());

        factory.Webhooks.Fail = true;
        try
        {
            Guid deliveryId;
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                deliveryId = (await db.WebhookDeliveries.AsNoTracking().SingleAsync(d => d.ApiKeyId == keyId)).Id;
                await scope.ServiceProvider.GetRequiredService<IWebhookDeliveryPass>().RunAsync(default);
            }

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var failed = await db.WebhookDeliveries.AsNoTracking().SingleAsync(d => d.Id == deliveryId);
                Assert.Equal((WebhookDeliveryStatus.Queued, 1), (failed.Status, failed.Attempts));
                Assert.True(failed.NextAttemptAt > DateTimeOffset.UtcNow);
                Assert.DoesNotContain(factory.Webhooks.Sent, call => call.DeliveryId == deliveryId);
                await db.WebhookDeliveries.Where(d => d.Id == deliveryId)
                    .ExecuteUpdateAsync(set => set.SetProperty(d => d.NextAttemptAt, DateTimeOffset.UtcNow.AddSeconds(-1)));
            }

            factory.Webhooks.Fail = false;
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<IWebhookDeliveryPass>().RunAsync(default);
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var delivered = await db.WebhookDeliveries.AsNoTracking().SingleAsync(d => d.Id == deliveryId);
                Assert.Equal((WebhookDeliveryStatus.Delivered, 2), (delivered.Status, delivered.Attempts));
                Assert.Single(factory.Webhooks.Sent, call => call.DeliveryId == deliveryId);
            }
        }
        finally
        {
            factory.Webhooks.Fail = false;
        }
    }

    [Fact]
    public async Task Webhook_attempts_stop_after_the_last_retry()
    {
        var owner = new ApiClient(factory);
        await owner.SignInAsync();
        var issued = await Issue(owner, canCreate: true, webhookUrl: "https://hooks.example.com/dead");
        var keyId = Guid.Parse(issued["key"]!["id"]!.ToString());
        using var client = Connect(issued);
        var voice = await ApiClient.ReadAsync(await UploadVoiceAsync(client));
        var job = await ApiClient.ReadAsync(await client.PostAsJsonAsync("api/v1/speech",
            new { voiceId = voice["id"]!.ToString(), text = "Hello" }));
        await owner.WaitUntilFinishedAsync(job["id"]!.ToString());

        factory.Webhooks.Fail = true;
        try
        {
            Guid deliveryId;
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                deliveryId = (await db.WebhookDeliveries.AsNoTracking().SingleAsync(d => d.ApiKeyId == keyId)).Id;
            }

            for (var attempt = 1; attempt <= 10; attempt++)
            {
                await using (var unlock = factory.Services.CreateAsyncScope())
                {
                    var db = unlock.ServiceProvider.GetRequiredService<AppDbContext>();
                    await db.WebhookDeliveries.Where(d => d.Id == deliveryId)
                        .ExecuteUpdateAsync(set => set.SetProperty(d => d.NextAttemptAt, DateTimeOffset.UtcNow.AddSeconds(-1)));
                }

                await using var scope = factory.Services.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IWebhookDeliveryPass>().RunAsync(default);
            }

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var dead = await db.WebhookDeliveries.AsNoTracking().SingleAsync(d => d.Id == deliveryId);
                Assert.Equal((WebhookDeliveryStatus.Failed, 10), (dead.Status, dead.Attempts));
                Assert.DoesNotContain(factory.Webhooks.Sent, call => call.DeliveryId == deliveryId);
            }
        }
        finally
        {
            factory.Webhooks.Fail = false;
        }
    }

}
