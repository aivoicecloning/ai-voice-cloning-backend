using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Speech;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

public sealed class QueueTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Slow_own_engine_does_not_hold_up_external_services()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();
        var slow = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            slow.Add(GetId(await ApiClient.ReadAsync(
                await client.CreateSpeechAsync(voiceId, FakeVoiceGateway.SlowText + (i == 0 ? "" : " "), "ru"))));
        }

        var external = await ApiClient.ReadAsync(await client.CreateSpeechAsync(voiceId, "Hello", allowExternal: true));

        Assert.Equal("completed", (await client.WaitUntilFinishedAsync(GetId(external)))["status"]!.GetValue<string>());
        foreach (var id in slow)
        {
            var job = await ApiClient.ReadAsync(await client.Http.GetAsync($"api/speech/{id}"));
            Assert.Contains(job["status"]!.GetValue<string>(), (string[])["queued", "running"]);
        }

        // The person can read the translation before the recording is ready.
        var first = await ApiClient.ReadAsync(await client.Http.GetAsync($"api/speech/{slow[0]}"));
        Assert.Equal($"ru:{FakeVoiceGateway.SlowText}", first["translatedText"]?.GetValue<string>());

        // The worker could not save a recording that has been renamed meanwhile.
        await ApiClient.AssertErrorAsync(
            await client.Http.PutAsJsonAsync($"api/speech/{slow[0]}/name", new { name = "Early" }), 409, "job_in_progress");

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
        Assert.Equal([(SpeechLane.Own, jobId)], queue.Take());

        await MakeOlderAsync(host, jobId, TimeSpan.FromMinutes(5));
        queue.IsEmpty = false;
        await RecoverAsync(host);
        Assert.Empty(queue.Take());

        queue.IsEmpty = true;
        await RecoverAsync(host);
        Assert.Equal([(SpeechLane.Own, jobId)], queue.Take());
        await RecoverAsync(host);
        Assert.Empty(queue.Take());

        // Even if others always wait, nobody is forgotten forever.
        await MakeOlderAsync(host, jobId, TimeSpan.FromHours(2));
        queue.IsEmpty = false;
        await RecoverAsync(host);
        Assert.Equal([(SpeechLane.Own, jobId)], queue.Take());
    }

    [Fact]
    public async Task Job_created_without_a_broker_is_published_when_it_is_back()
    {
        var queue = new RecordingQueue { IsBroken = true, IsEmpty = false };
        await using var host = WithQueue(queue);
        var jobId = await OrderAsync(host, allowExternal: true);
        await MakeOlderAsync(host, jobId, TimeSpan.FromMinutes(1));

        await Assert.ThrowsAsync<IOException>(() => RecoverAsync(host));
        queue.IsBroken = false;
        await RecoverAsync(host);

        Assert.Equal([(SpeechLane.External, jobId)], queue.Take());
    }

    private WebApplicationFactory<Program> WithQueue(RecordingQueue queue) => factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.AddSingleton<ISpeechQueue>(queue)));

    private static async Task<Guid> OrderAsync(WebApplicationFactory<Program> host, bool allowExternal = false)
    {
        var client = new ApiClient(host);
        await client.SignInAsync();
        var voiceId = await client.CreateVoiceAsync();
        return Guid.Parse(GetId(await ApiClient.ReadAsync(
            await client.CreateSpeechAsync(voiceId, "Hello", allowExternal: allowExternal))));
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
        private List<(SpeechLane, Guid)> _published = [];

        public bool IsEmpty { get; set; } = true;
        public bool IsBroken { get; set; }

        public Task EnqueueAsync(SpeechLane lane, Guid jobId, CancellationToken ct)
        {
            if (IsBroken)
            {
                throw new IOException("No broker");
            }

            _published.Add((lane, jobId));
            return Task.CompletedTask;
        }

        public Task<bool> IsEmptyAsync(SpeechLane lane, CancellationToken ct) => Task.FromResult(IsEmpty);

        public List<(SpeechLane, Guid)> Take()
        {
            var published = _published;
            _published = [];
            return published;
        }
    }
}
