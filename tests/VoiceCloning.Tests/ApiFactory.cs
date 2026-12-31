using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Infrastructure.Messaging;

namespace VoiceCloning.Tests;

/// <summary>The API and the queue consumer running together against real PostgreSQL and RabbitMQ.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18.6-alpine3.24").Build();
    private readonly RabbitMqContainer _broker = new RabbitMqBuilder("rabbitmq:4-alpine").Build();
    private readonly string _files = Directory.CreateTempSubdirectory("voice-tests-").FullName;

    internal FakeVoiceGateway Gateway { get; } = new();
    internal FakeWebhookSender Webhooks { get; } = new();

    public Task InitializeAsync() => Task.WhenAll(_database.StartAsync(), _broker.StartAsync());

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_database.DisposeAsync().AsTask(), _broker.DisposeAsync().AsTask());
        Directory.Delete(_files, recursive: true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", _database.GetConnectionString());
        builder.UseSetting("RabbitMq:Uri", _broker.GetConnectionString());
        builder.UseSetting("Storage:Root", Path.Combine(_files, "files"));
        builder.UseSetting("DataProtection:KeysDirectory", Path.Combine(_files, "keys"));
        builder.UseSetting("Billing:TestPaymentsEnabled", "true");
        builder.UseSetting("Billing:SignUpBonus", "3000");
        // Tests about something else must not stumble over the limits of a free account.
        builder.UseSetting("Billing:FreeLimits:Voices", "20");
        builder.UseSetting("Billing:FreeLimits:Projects", "100");
        builder.UseSetting("Billing:FreeLimits:ActiveJobs", "3");
        builder.UseSetting("Billing:FreeLimits:SeveralTexts", "true");
        builder.UseSetting("Billing:FreeLimits:Api", "true");
        builder.UseSetting("Speech:MaxAttempts", "1");
        builder.UseSetting("Speech:HeartbeatEvery", "00:00:01");
        builder.UseSetting("RabbitMq:CapacityPeriod", "00:00:00.2");
        builder.UseSetting("Admin:Emails:0", "admin@example.com");
        builder.UseSetting("RateLimits:ExpensivePerMinute", "10000");
        builder.ConfigureTestServices(services => services
            .AddSingleton<IGatewayCapabilities>(Gateway)
            .AddSingleton<IGatewayCapacity>(Gateway)
            .AddSingleton<ISpeechGateway>(Gateway)
            .AddSingleton<ITrainingGateway>(Gateway)
            .AddSingleton<IWebhookSender>(Webhooks)
            .AddSingleton<IGoogleTokenVerifier, FakeGoogleTokenVerifier>()
            .AddSingleton<ITelegramTokenVerifier, FakeTelegramTokenVerifier>()
            .AddHostedService<SpeechJobConsumer>());
    }
}

internal sealed class FakeVoiceGateway : IGatewayCapabilities, IGatewayCapacity, ISpeechGateway, ITrainingGateway
{
    public bool IsEnabled => true;

    public const string FailingText = "this text fails";
    public const string SlowText = "this text takes long";

    private readonly TaskCompletionSource _slowEngine = new();

    public void FinishSlowTexts() => _slowEngine.TrySetResult();

    public Task<GatewayCapabilities> GetCapabilitiesAsync(CancellationToken ct) =>
        Task.FromResult(new GatewayCapabilities(["en", "km", "ru"], ["en", "ru"]));

    public int Capacity { get; set; } = 4;

    public Task<int> GetCapacityAsync(CancellationToken ct) => Task.FromResult(Capacity);

    /// <summary>Tells only Russian from English.</summary>
    public Task<string> TranslateAsync(string text, string targetLanguage, CancellationToken ct)
    {
        var isRussian = text.Any(letter => letter is >= 'А' and <= 'я');
        return Task.FromResult(isRussian == (targetLanguage == "ru") ? text : $"{targetLanguage}:{text}");
    }

    public async Task<SynthesizedSpeech> SynthesizeAsync(SynthesisRequest request, CancellationToken ct)
    {
        LastAdapter = request.Adapter;
        Seeds.Add(request.Seed);
        if (request.Text.EndsWith(SlowText))
        {
            await _slowEngine.Task.WaitAsync(ct);
        }

        return request.Text == FailingText
            ? throw new VoiceGatewayException("generation_failed", isTransient: true, "Boom")
            : new SynthesizedSpeech("audio"u8.ToArray(), "audio/mpeg", UsedFallback: true);
    }

    public TrainingStatus TrainingStatus { get; set; } = TrainingStatus.Running;
    public VoiceGatewayException? TrainingError { get; set; }
    public VoiceGatewayException? TrainingStatusError { get; set; }
    public List<TrainingRequest> Trainings { get; } = [];
    public List<string> CancelledTrainings { get; } = [];
    public Uri? LastAdapter { get; private set; }
    public ConcurrentBag<int?> Seeds { get; } = [];

    public Task<string> StartTrainingAsync(TrainingRequest request, CancellationToken ct)
    {
        if (TrainingError is { } error)
        {
            throw error;
        }

        Trainings.Add(request);
        return Task.FromResult($"job{Trainings.Count}");
    }

    public Task<TrainingStatus> GetTrainingStatusAsync(string id, CancellationToken ct) =>
        TrainingStatusError is { } error ? throw error : Task.FromResult(TrainingStatus);

    public Task CancelTrainingAsync(string id, CancellationToken ct)
    {
        CancelledTrainings.Add(id);
        return Task.CompletedTask;
    }
}

internal sealed record WebhookCall(Guid DeliveryId, string EventType, string Payload, Guid ApiKeyId);

internal sealed class FakeWebhookSender : IWebhookSender
{
    public ConcurrentQueue<WebhookCall> Sent { get; } = new();
    public bool Fail { get; set; }

    public Task SendAsync(WebhookDelivery delivery, ApiKey key, CancellationToken ct)
    {
        if (Fail)
        {
            throw new HttpRequestException("The receiver is down.");
        }

        Sent.Enqueue(new WebhookCall(delivery.Id, delivery.EventType, delivery.Payload, key.Id));
        return Task.CompletedTask;
    }
}

/// <summary>Treats the token itself as the Google account name.</summary>
internal sealed class FakeGoogleTokenVerifier : IGoogleTokenVerifier
{
    public Task<GoogleIdentity?> VerifyIdTokenAsync(string idToken, CancellationToken ct) => VerifyAsync(idToken);

    public Task<GoogleIdentity?> VerifyAccessTokenAsync(string accessToken, CancellationToken ct) =>
        VerifyAsync(accessToken);

    private static Task<GoogleIdentity?> VerifyAsync(string token) =>
        Task.FromResult(token == "invalid" ? null : new GoogleIdentity(token, $"{token}@example.com", token));
}

/// <summary>Treats the token itself as the Telegram user id.</summary>
internal sealed class FakeTelegramTokenVerifier : ITelegramTokenVerifier
{
    public Task<TelegramIdentity?> VerifyAsync(string idToken, CancellationToken ct) =>
        Task.FromResult(long.TryParse(idToken, out var id) ? new TelegramIdentity(id, $"Person {id}") : null);
}
