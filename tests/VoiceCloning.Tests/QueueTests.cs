using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Speech;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

public sealed class QueueTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task As_many_recordings_are_made_at_once_as_the_gateway_allows()
    {
        factory.Gateway.Capacity = 2;
        await Task.Delay(TimeSpan.FromSeconds(1));
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();
        var slow = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            slow.Add(GetId(await ApiClient.ReadAsync(
                await client.CreateSpeechAsync(voiceId, FakeVoiceGateway.SlowText + (i == 0 ? "" : " "), "ru"))));
            await WaitForStatusAsync(client, slow[i], "running");
        }

        // The permission to use external services gives no other place in the queue.
        var third = GetId(await ApiClient.ReadAsync(await client.CreateSpeechAsync(voiceId, "Hello", allowExternal: true)));
        await Task.Delay(TimeSpan.FromSeconds(2));
        Assert.Equal("queued", await GetStatusAsync(client, third));

        factory.Gateway.Capacity = 3;
        Assert.Equal("completed", (await client.WaitUntilFinishedAsync(third))["status"]!.GetValue<string>());
        foreach (var id in slow)
        {
            Assert.Equal("running", await GetStatusAsync(client, id));
        }

        // The person can read the translation before the recording is ready.
        var first = await ApiClient.ReadAsync(await client.Http.GetAsync($"api/speech/{slow[0]}"));
        Assert.Equal($"ru:{FakeVoiceGateway.SlowText}", first["translatedText"]?.GetValue<string>());

        // The worker could not save a recording that has been renamed meanwhile.
        await ApiClient.AssertErrorAsync(
            await client.Http.PutAsJsonAsync($"api/speech/{slow[0]}/name", new { name = "Early" }), 409, "job_in_progress");

        // The worker says that it is alive while it makes a recording.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var alive = scope.ServiceProvider.GetRequiredService<AppDbContext>().SpeechHeartbeats;
            Assert.True(await alive.AnyAsync(h => h.JobId == Guid.Parse(slow[0])));
        }

        factory.Gateway.FinishSlowTexts();
        foreach (var id in slow)
        {
            Assert.Equal("completed", (await client.WaitUntilFinishedAsync(id))["status"]!.GetValue<string>());
        }
    }

    [Fact]
    public async Task Waiting_job_is_published_again_only_when_its_message_is_lost()
    {
        var queue = new RecordingQueue();
        await using var host = WithQueue(queue);
        var jobId = await OrderAsync(host);
        Assert.Equal([jobId], queue.Take());

        await MakeOlderAsync(host, jobId, TimeSpan.FromMinutes(5));
        queue.IsEmpty = false;
        await RecoverAsync(host);
        Assert.Empty(queue.Take());

        queue.IsEmpty = true;
        await RecoverAsync(host);
        Assert.Equal([jobId], queue.Take());
        await RecoverAsync(host);
        Assert.Empty(queue.Take());

        // Even if others always wait, nobody is forgotten forever.
        await MakeOlderAsync(host, jobId, TimeSpan.FromHours(2));
        queue.IsEmpty = false;
        await RecoverAsync(host);
        Assert.Equal([jobId], queue.Take());
    }

    [Fact]
    public async Task Job_created_without_a_broker_is_published_when_it_is_back()
    {
        var queue = new RecordingQueue { IsBroken = true, IsEmpty = false };
        await using var host = WithQueue(queue);
        var jobId = await OrderAsync(host);
        await MakeOlderAsync(host, jobId, TimeSpan.FromMinutes(1));

        await Assert.ThrowsAsync<IOException>(() => RecoverAsync(host));
        queue.IsBroken = false;
        await RecoverAsync(host);

        Assert.Equal([jobId], queue.Take());
    }

    [Fact]
    public async Task Recording_is_taken_from_a_worker_only_when_it_gives_no_sign_of_life()
    {
        await using var host = WithQueue(new RecordingQueue());
        var jobId = await OrderAsync(host);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var heartbeat = scope.ServiceProvider.GetRequiredService<ISpeechHeartbeat>();
        var job = await db.SpeechJobs.SingleAsync(j => j.Id == jobId);

        // Nobody makes it yet, so the sign is ignored.
        await heartbeat.MarkAliveAsync([jobId], DateTimeOffset.UtcNow, default);
        Assert.False(await db.SpeechHeartbeats.AnyAsync(h => h.JobId == jobId));

        job.Start(DateTimeOffset.UtcNow.AddHours(-1));
        await db.SaveChangesAsync();
        await heartbeat.MarkAliveAsync([jobId, Guid.NewGuid()], DateTimeOffset.UtcNow.AddMinutes(-10), default);
        await heartbeat.MarkAliveAsync([jobId], DateTimeOffset.UtcNow.AddMinutes(-3), default);
        await RecoverAsync(host);
        Assert.Equal(SpeechJobStatus.Running, await ReadStatusAsync(db, jobId));

        // The worker can still save its result: the signs do not change the job itself.
        job.SetTranslation("Hi");
        await db.SaveChangesAsync();

        await heartbeat.MarkAliveAsync([jobId], DateTimeOffset.UtcNow.AddMinutes(-5), default);
        await RecoverAsync(host);
        Assert.Equal(SpeechJobStatus.Failed, await ReadStatusAsync(db, jobId));
    }

    [Fact]
    public async Task Permission_for_external_services_is_saved_in_the_account_and_counts_everywhere()
    {
        await using var host = WithQueue(new RecordingQueue());
        var client = new ApiClient(host);
        await ApiClient.AssertErrorAsync(await AllowAsync(client, true), 401, "sign_in_required");
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();
        Assert.False(await IsAllowedAsync(host, client, new { voiceId, text = "First" }));

        Assert.True((await ApiClient.ReadAsync(await AllowAsync(client, true)))["allowExternal"]!.GetValue<bool>());
        var session = await ApiClient.ReadAsync(await client.Http.GetAsync("api/session"));
        Assert.True(session["allowExternal"]!.GetValue<bool>());
        Assert.True(await IsAllowedAsync(host, client, new { voiceId, text = "Second" }));

        // An older application still sends its own answer.
        Assert.False(await IsAllowedAsync(host, client, new { voiceId, text = "Third", allowExternal = false }));

        await FinishAllAsync(host);
        await AllowAsync(client, false);
        Assert.False(await IsAllowedAsync(host, client, new { voiceId, text = "Fourth" }));
    }

    private static Task<HttpResponseMessage> AllowAsync(ApiClient client, bool isAllowed) =>
        client.Http.PutAsJsonAsync("api/session/external-consent", new { isAllowed });

    private static async Task<bool> IsAllowedAsync(
        WebApplicationFactory<Program> host, ApiClient client, object order)
    {
        var id = Guid.Parse(GetId(await ApiClient.ReadAsync(await client.Http.PostAsJsonAsync("api/speech", order))));
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.SpeechJobs.Where(j => j.Id == id).Select(j => j.AllowExternal).SingleAsync();
    }

    /// <summary>A free account may have only a few recordings waiting at once.</summary>
    private static async Task FinishAllAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().SpeechJobs
            .Where(j => j.Status == SpeechJobStatus.Queued)
            .ExecuteUpdateAsync(set => set.SetProperty(j => j.Status, SpeechJobStatus.Failed));
    }

    private static Task<SpeechJobStatus> ReadStatusAsync(AppDbContext db, Guid jobId) =>
        db.SpeechJobs.Where(j => j.Id == jobId).Select(j => j.Status).SingleAsync();

    private static async Task<string> GetStatusAsync(ApiClient client, string id) =>
        (await ApiClient.ReadAsync(await client.Http.GetAsync($"api/speech/{id}")))["status"]!.GetValue<string>();

    private static async Task WaitForStatusAsync(ApiClient client, string id, string status)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (await GetStatusAsync(client, id) != status)
        {
            await Task.Delay(100, timeout.Token);
        }
    }

    private WebApplicationFactory<Program> WithQueue(RecordingQueue queue) => factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.AddSingleton<ISpeechQueue>(queue)));

    private static async Task<Guid> OrderAsync(WebApplicationFactory<Program> host)
    {
        var client = new ApiClient(host);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();
        return Guid.Parse(GetId(await ApiClient.ReadAsync(
            await client.CreateSpeechAsync(voiceId, "Hello"))));
    }

    private static async Task RecoverAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISpeechJobRecovery>().RunAsync(default);
    }

    private static async Task MakeOlderAsync(WebApplicationFactory<Program> host, Guid jobId, TimeSpan age)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().SpeechJobs
            .Where(j => j.Id == jobId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(j => j.UpdatedAt, j => j.UpdatedAt - age)
                .SetProperty(j => j.PublishedAt, j => j.PublishedAt - age));
    }

    private static string GetId(JsonNode job) => job["id"]!.GetValue<string>();

    private sealed class RecordingQueue : ISpeechQueue
    {
        private List<Guid> _published = [];

        public bool IsEmpty { get; set; } = true;
        public bool IsBroken { get; set; }

        public Task EnqueueAsync(Guid jobId, CancellationToken ct)
        {
            if (IsBroken)
            {
                throw new IOException("No broker");
            }

            _published.Add(jobId);
            return Task.CompletedTask;
        }

        public Task<bool> IsEmptyAsync(CancellationToken ct) => Task.FromResult(IsEmpty);

        public List<Guid> Take()
        {
            var published = _published;
            _published = [];
            return published;
        }
    }
}
