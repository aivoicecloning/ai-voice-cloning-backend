using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Voices;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

/// <summary>
/// With a real bucket, because the links and their signatures are what can go wrong. A server without the bucket must not
/// run next to it: both take recordings from the same queue.
/// </summary>
public sealed class VoiceTrainingTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const string AccessKey = "GK0123456789abcdef0123456789abcdef";
    private const string SecretKey = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private const string Settings =
        """
        metadata_dir = "/tmp/meta"
        data_dir = "/tmp/data"
        db_engine = "sqlite"
        replication_factor = 1
        rpc_bind_addr = "127.0.0.1:3901"
        rpc_public_addr = "127.0.0.1:3901"
        rpc_secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
        [s3_api]
        s3_region = "garage"
        api_bind_addr = "0.0.0.0:3900"
        """;

    private readonly IContainer _bucket = new ContainerBuilder("dxflrs/garage:v2.6.0")
        .WithCommand("/garage", "server", "--single-node", "--default-bucket")
        .WithResourceMapping(Encoding.UTF8.GetBytes(Settings), FilePath.Of("/etc/garage.toml"))
        .WithEnvironment("GARAGE_DEFAULT_ACCESS_KEY", AccessKey)
        .WithEnvironment("GARAGE_DEFAULT_SECRET_KEY", SecretKey)
        .WithEnvironment("GARAGE_DEFAULT_BUCKET", "voices")
        .WithPortBinding(3900, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r
            .ForPort(3900).ForStatusCode(System.Net.HttpStatusCode.Forbidden)))
        .Build();

    private readonly HttpClient _internet = new();
    private WebApplicationFactory<Program> _host = null!;

    public async Task InitializeAsync()
    {
        await _bucket.StartAsync();
        _host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Storage:Training:Bucket", "voices");
            builder.UseSetting("Storage:Training:ServiceUrl", $"http://localhost:{_bucket.GetMappedPublicPort(3900)}");
            builder.UseSetting("Storage:Training:PublicUrl", $"http://127.0.0.1:{_bucket.GetMappedPublicPort(3900)}");
            builder.UseSetting("Storage:Training:Region", "garage");
            builder.UseSetting("Storage:Training:AccessKey", AccessKey);
            builder.UseSetting("Storage:Training:SecretKey", SecretKey);
            builder.UseSetting("Billing:FreeLimits:Trainings", "1");
        });
        factory.Gateway.TrainingStatus = TrainingStatus.Running;
        factory.Gateway.TrainingError = null;
        factory.Gateway.TrainingStatusError = null;
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        await _bucket.DisposeAsync();
    }

    [Fact]
    public async Task Trained_voice_is_used_for_speech_and_disappears_with_the_voice()
    {
        var (client, voiceId) = await SignInWithVoiceAsync();
        Assert.True((await GetAsync(client, voiceId))["isAllowed"]!.GetValue<bool>());
        var ordered = await ApiClient.ReadAsync(await TrainAsync(client, voiceId));
        Assert.Equal("queued", ordered["status"]!.GetValue<string>());
        var session = await ApiClient.ReadAsync(await client.Http.GetAsync("api/session"));
        Assert.Equal(voiceId.ToString(), Assert.Single(session["activeTrainingVoiceIds"]!.AsArray())!.GetValue<string>());
        await ApiClient.AssertErrorAsync(await TrainAsync(client, voiceId), 409, "training_in_progress");

        await RunPassAsync();
        var order = factory.Gateway.Trainings[^1];
        Assert.Equal("recording", await _internet.GetStringAsync(order.Recording));
        await PutAsync(order.Adapter, "weights");
        await PutAsync(order.Result, """{"status": "completed", "clips": 90}""");
        await RunPassAsync();
        Assert.Equal("running", await GetStatusAsync(client, voiceId));

        factory.Gateway.TrainingStatus = TrainingStatus.Completed;
        await RunPassAsync();
        var state = await GetAsync(client, voiceId);
        Assert.Equal("completed", state["latest"]!["status"]!.GetValue<string>());
        Assert.False(state["isAllowed"]!.GetValue<bool>());
        Assert.Equal("training_limit_reached", state["unavailableCode"]!.GetValue<string>());
        await ApiClient.AssertErrorAsync(await TrainAsync(client, voiceId), 402, "training_limit_reached");
        // The long recording of a person is not kept.
        Assert.False((await _internet.GetAsync(order.Recording)).IsSuccessStatusCode);

        var job = await ApiClient.ReadAsync(await client.CreateSpeechAsync(voiceId, "Hello"));
        await client.WaitUntilFinishedAsync(job["id"]!.GetValue<string>());
        var adapter = await _internet.GetAsync(factory.Gateway.LastAdapter);
        Assert.Equal("weights", await adapter.Content.ReadAsStringAsync());
        Assert.True(adapter.Headers.CacheControl!.NoStore);

        (await client.Http.DeleteAsync($"api/voices/{voiceId}")).EnsureSuccessStatusCode();
        Assert.False((await _internet.GetAsync(factory.Gateway.LastAdapter)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Unsuitable_recording_is_explained_and_does_not_count()
    {
        var (client, voiceId) = await SignInWithVoiceAsync();
        await ApiClient.ReadAsync(await TrainAsync(client, voiceId));
        await RunPassAsync();
        await PutAsync(factory.Gateway.Trainings[^1].Result, """{"status": "failed", "error": "not_enough_speech"}""");
        factory.Gateway.TrainingStatus = TrainingStatus.Failed;
        await RunPassAsync();

        var state = await GetAsync(client, voiceId);
        Assert.Equal("not_enough_speech", state["latest"]!["errorCode"]!.GetValue<string>());
        Assert.True(state["isAllowed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Training_waits_while_the_service_is_unavailable()
    {
        var (client, voiceId) = await SignInWithVoiceAsync();
        await ApiClient.ReadAsync(await TrainAsync(client, voiceId));
        factory.Gateway.TrainingError = new VoiceGatewayException("budget_used_up", isTransient: true, "Too much");
        await RunPassAsync();
        Assert.Equal("queued", await GetStatusAsync(client, voiceId));

        factory.Gateway.TrainingError = null;
        factory.Gateway.TrainingStatusError = null;
        await RunPassAsync();
        Assert.Equal("running", await GetStatusAsync(client, voiceId));
    }

    [Fact]
    public async Task Lost_training_job_fails_instead_of_waiting_forever()
    {
        var (client, voiceId) = await SignInWithVoiceAsync();
        await ApiClient.ReadAsync(await TrainAsync(client, voiceId));
        await RunPassAsync();
        factory.Gateway.TrainingStatusError = new VoiceGatewayException("not_found", isTransient: false, "Gone");
        await RunPassAsync();

        var state = await GetAsync(client, voiceId);
        Assert.Equal("failed", state["latest"]!["status"]!.GetValue<string>());
        Assert.Equal("training_failed", state["latest"]!["errorCode"]!.GetValue<string>());
        Assert.True(state["isAllowed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Cancelled_training_gives_the_gpu_back()
    {
        var (client, voiceId) = await SignInWithVoiceAsync();
        await ApiClient.ReadAsync(await TrainAsync(client, voiceId));
        await RunPassAsync();
        (await client.Http.DeleteAsync($"api/voices/{voiceId}/training")).EnsureSuccessStatusCode();

        Assert.Equal("cancelled", await GetStatusAsync(client, voiceId));
        Assert.Equal($"job{factory.Gateway.Trainings.Count}", factory.Gateway.CancelledTrainings[^1]);
        Assert.False((await _internet.GetAsync(factory.Gateway.Trainings[^1].Recording)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Voice_of_somebody_else_and_a_voice_without_consent_are_refused()
    {
        var (client, voiceId) = await SignInWithVoiceAsync();
        await ApiClient.AssertErrorAsync(await TrainAsync(client, voiceId, consent: false), 400, "consent_required");
        var (stranger, _) = await SignInWithVoiceAsync();
        await ApiClient.AssertErrorAsync(await TrainAsync(stranger, voiceId), 404, "not_found");
        await ApiClient.AssertErrorAsync(
            await stranger.Http.GetAsync($"api/voices/{voiceId}/training"), 404, "not_found");
    }

    private async Task<(ApiClient Client, string VoiceId)> SignInWithVoiceAsync()
    {
        var client = new ApiClient(_host);
        await client.SignInAsync();
        return (client, await client.CreateVoiceAsync());
    }

    internal static Task<HttpResponseMessage> TrainAsync(ApiClient client, string voiceId, bool consent = true)
    {
        var file = new ByteArrayContent("recording"u8.ToArray())
        {
            Headers = { ContentType = new MediaTypeHeaderValue("audio/mpeg") },
        };
        return client.Http.PostAsync($"api/voices/{voiceId}/training", new MultipartFormDataContent
        {
            { new StringContent(consent ? "true" : "false"), "consentConfirmed" },
            { file, "recording", "long.mp3" },
        });
    }

    private static async Task<JsonNode> GetAsync(ApiClient client, string voiceId) =>
        await ApiClient.ReadAsync(await client.Http.GetAsync($"api/voices/{voiceId}/training"));

    private static async Task<string> GetStatusAsync(ApiClient client, string voiceId) =>
        (await GetAsync(client, voiceId))["latest"]!["status"]!.GetValue<string>();

    private async Task PutAsync(Uri link, string content) =>
        (await _internet.PutAsync(link, new ByteArrayContent(Encoding.UTF8.GetBytes(content)))).EnsureSuccessStatusCode();

    private async Task RunPassAsync()
    {
        await using var scope = _host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IVoiceTrainingPass>().RunAsync(default);
    }

    [Fact]
    public async Task Api_key_can_start_follow_and_cancel_training()
    {
        var (browser, voiceId) = await SignInWithVoiceAsync();
        var issued = await ApiClient.ReadAsync(await browser.Http.PostAsJsonAsync("api/keys",
            new { name = "Trainer", canCreate = true }));
        using var client = _host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issued["secret"]!.ToString());

        using var readOnlyClient = _host.CreateClient();
        var readOnly = await ApiClient.ReadAsync(await browser.Http.PostAsJsonAsync("api/keys", new { name = "Reader" }));
        readOnlyClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", readOnly["secret"]!.ToString());
        Assert.Equal(403, (int)(await readOnlyClient.PostAsync(
            $"api/v1/voices/{voiceId}/training", TrainingForm())).StatusCode);
        Assert.Equal(403, (int)(await readOnlyClient.DeleteAsync($"api/v1/voices/{voiceId}/training")).StatusCode);

        var started = await client.PostAsync($"api/v1/voices/{voiceId}/training", TrainingForm());
        Assert.Equal(202, (int)started.StatusCode);
        var ordered = await ApiClient.ReadAsync(started);
        var trainingId = ordered["id"]!.ToString();
        Assert.NotEqual(Guid.Empty, Guid.Parse(trainingId));
        Assert.EndsWith($"api/v1/voices/{voiceId}/training", started.Headers.Location!.ToString());

        var state = await ApiClient.ReadAsync(await client.GetAsync($"api/v1/voices/{voiceId}/training"));
        Assert.Equal(trainingId, state["latest"]!["id"]!.ToString());
        Assert.Equal("queued", state["latest"]!["status"]!.ToString());
        Assert.Equal(204, (int)(await client.DeleteAsync($"api/v1/voices/{voiceId}/training")).StatusCode);
        state = await ApiClient.ReadAsync(await client.GetAsync($"api/v1/voices/{voiceId}/training"));
        Assert.Equal("cancelled", state["latest"]!["status"]!.ToString());
    }

    [Fact]
    public async Task Training_objects_are_visible_to_the_ordering_key_library_or_manager_only()
    {
        var (browser, voiceId) = await SignInWithVoiceAsync();
        var creator = Connect(browser, await IssueKeyAsync(browser, new { name = "Creator", canCreate = true }));
        var other = Connect(browser, await IssueKeyAsync(browser, new { name = "Other", canCreate = true }));
        var reader = Connect(browser, await IssueKeyAsync(browser, new { name = "Reader", canReadLibrary = true }));
        var manager = Connect(browser, await IssueKeyAsync(browser, new { name = "Manager", canManage = true }));

        Assert.Equal(HttpStatusCode.Accepted,
            (await creator.PostAsync($"api/v1/voices/{voiceId}/training", TrainingForm())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"api/v1/voices/{voiceId}/training")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync($"api/v1/voices/{voiceId}/training")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"api/v1/voices/{voiceId}/training")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await manager.DeleteAsync($"api/v1/voices/{voiceId}/training")).StatusCode);
        var state = await ApiClient.ReadAsync(await creator.GetAsync($"api/v1/voices/{voiceId}/training"));
        Assert.Equal("cancelled", state["latest"]!["status"]!.ToString());
    }

    private HttpClient Connect(ApiClient browser, JsonNode issued)
    {
        var client = _host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issued["secret"]!.ToString());
        return client;
    }

    private static async Task<JsonNode> IssueKeyAsync(ApiClient browser, object request) =>
        await ApiClient.ReadAsync(await browser.Http.PostAsJsonAsync("api/keys", request));

    [Fact]
    public async Task Simultaneous_training_starts_do_not_produce_two_running_trainings()
    {
        var (browser, voiceId) = await SignInWithVoiceAsync();
        var issued = await ApiClient.ReadAsync(await browser.Http.PostAsJsonAsync("api/keys",
            new { name = "Trainer", canCreate = true }));
        using var client = _host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issued["secret"]!.ToString());

        var first = client.PostAsync($"api/v1/voices/{voiceId}/training", TrainingForm());
        var second = client.PostAsync($"api/v1/voices/{voiceId}/training", TrainingForm());
        var statuses = new[] { (await first).StatusCode, (await second).StatusCode };

        Assert.Contains(HttpStatusCode.Accepted, statuses);
        Assert.Contains(HttpStatusCode.Conflict, statuses);
        Assert.DoesNotContain(HttpStatusCode.InternalServerError, statuses);
    }

    private static MultipartFormDataContent TrainingForm(bool consent = true) => new()
    {
        { new StringContent(consent ? "true" : "false"), "consentConfirmed" },
        { new ByteArrayContent("recording"u8.ToArray()), "recording", "long.mp3" },
    };


    [Fact]
    public async Task Simultaneous_training_starts_cannot_pass_the_plan_quota()
    {
        var (browser, firstVoice) = await SignInWithVoiceAsync();
        var secondVoice = await browser.CreateVoiceAsync();
        var issued = await ApiClient.ReadAsync(await browser.Http.PostAsJsonAsync("api/keys",
            new { name = "Trainer", canCreate = true }));
        using var client = _host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issued["secret"]!.ToString());

        var first = client.PostAsync($"api/v1/voices/{firstVoice}/training", TrainingForm());
        var second = client.PostAsync($"api/v1/voices/{secondVoice}/training", TrainingForm());
        var statuses = new[] { (await first).StatusCode, (await second).StatusCode };

        Assert.Contains(HttpStatusCode.Accepted, statuses);
        Assert.Contains(HttpStatusCode.PaymentRequired, statuses);
        Assert.DoesNotContain(HttpStatusCode.InternalServerError, statuses);
    }

    [Fact]
    public async Task Completed_training_writes_a_webhook_for_the_ordering_key()
    {
        var (browser, voiceId) = await SignInWithVoiceAsync();
        var issued = await ApiClient.ReadAsync(await browser.Http.PostAsJsonAsync("api/keys",
            new { name = "Trainer", canCreate = true, webhookUrl = "https://hooks.example.com/training" }));
        var keyId = Guid.Parse(issued["key"]!["id"]!.ToString());
        using var client = _host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issued["secret"]!.ToString());

        var started = await ApiClient.ReadAsync(await client.PostAsync($"api/v1/voices/{voiceId}/training", TrainingForm()));
        var trainingId = started["id"]!.ToString();
        await RunPassAsync();
        var order = factory.Gateway.Trainings[^1];
        await PutAsync(order.Adapter, "weights");
        await PutAsync(order.Result, """{"status": "completed", "clips": 90}""");
        factory.Gateway.TrainingStatus = TrainingStatus.Completed;
        await RunPassAsync();

        await using var scope = _host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var delivery = await db.WebhookDeliveries.AsNoTracking()
            .SingleAsync(d => d.ApiKeyId == keyId && d.EventType == WebhookEvents.VoiceTrainingCompleted);
        Assert.Contains($"\"trainingId\":\"{trainingId}\"", delivery.Payload);
        Assert.Contains($"\"voiceId\":\"{voiceId}\"", delivery.Payload);
    }

}
