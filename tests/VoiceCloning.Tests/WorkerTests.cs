using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VoiceCloning.Application;
using VoiceCloning.Infrastructure;
using VoiceCloning.Infrastructure.Messaging;
using VoiceCloning.Infrastructure.Persistence;
using VoiceCloning.Worker;

namespace VoiceCloning.Tests;

public sealed class ApiOnlyFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
            services.Remove(services.Single(s => s.ImplementationType == typeof(SpeechJobConsumer))));
    }
}

public sealed class WorkerTests(ApiOnlyFactory api) : IClassFixture<ApiOnlyFactory>
{
    [Fact]
    public async Task Independent_worker_processes_a_pending_job_and_the_api_serves_its_audio()
    {
        var client = new ApiClient(api);
        await client.SignInAsync();
        var response = await client.CreateSpeechAsync(await client.CreateVoiceAsync(), "Hello");
        var job = await ApiClient.ReadAsync(response);
        var id = job["id"]!.GetValue<string>();
        Assert.Equal("queued", job["status"]!.GetValue<string>());

        var config = api.Services.GetRequiredService<IConfiguration>();
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        foreach (var key in new[] { "ConnectionStrings:Database", "RabbitMq:Uri", "Storage:Root" })
        {
            builder.Configuration[key] = config[key] ?? throw new InvalidOperationException(key);
        }

        builder.Services.AddApplication().AddInfrastructure(builder.Configuration).AddWorker();
        var worker = builder.Build();
        await using var lifetime = (IAsyncDisposable)worker;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await worker.Services.WaitForMigrationsAsync(timeout.Token);
        await worker.StartAsync(timeout.Token);
        try
        {
            var finished = await client.WaitUntilFinishedAsync(id);
            Assert.Equal("completed", finished["status"]!.GetValue<string>());
            using var audio = await client.Http.GetAsync($"api/speech/{id}/audio", timeout.Token);
            audio.EnsureSuccessStatusCode();
            Assert.Equal("audio/wav", audio.Content.Headers.ContentType?.MediaType);
            Assert.NotEmpty(await audio.Content.ReadAsByteArrayAsync(timeout.Token));
        }
        finally
        {
            await worker.StopAsync(TimeSpan.FromSeconds(10));
        }
    }
}
