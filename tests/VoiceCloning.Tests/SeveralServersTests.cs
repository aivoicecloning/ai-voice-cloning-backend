using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.Redis;

namespace VoiceCloning.Tests;

/// <summary>Two copies of the API that share only the database, the broker, Redis and a bucket.</summary>
public sealed class SeveralServersTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const string Bucket = "voices";

    private readonly RedisContainer _redis = new RedisBuilder("valkey/valkey:9.2.2-alpine3.25").Build();
    private readonly IContainer _storage = new ContainerBuilder("versity/versitygw:v1.12.0")
        .WithPortBinding(7070, assignRandomHostPort: true)
        .WithEnvironment("ROOT_ACCESS_KEY", "access")
        .WithEnvironment("ROOT_SECRET_KEY", "secret-key")
        // A folder in the data directory is a bucket.
        .WithEntrypoint("sh", "-c", $"mkdir -p /data/{Bucket} && versitygw --health /health posix /data")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
            request => request.ForPort(7070).ForPath("/health")))
        .Build();

    public Task InitializeAsync() => Task.WhenAll(_redis.StartAsync(), _storage.StartAsync());

    public Task DisposeAsync() => Task.WhenAll(_redis.DisposeAsync().AsTask(), _storage.DisposeAsync().AsTask());

    [Fact]
    public async Task Session_and_files_work_on_every_copy()
    {
        await using var first = CreateCopy();
        await using var second = CreateCopy();
        var client = new ApiClient(first);
        using var start = await client.Http.PostAsJsonAsync("api/session/google", new { idToken = "maria" });
        var cookie = start.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        var voiceId = await client.CreateVoiceAsync();

        var other = second.CreateClient();
        other.DefaultRequestHeaders.Add("Cookie", cookie);
        var sample = await other.GetByteArrayAsync($"api/voices/{voiceId}/sample");
        Assert.Equal("RIFF"u8.ToArray(), sample[..4]);

        // Safari plays only what can be read in ranges.
        var request = new HttpRequestMessage(HttpMethod.Get, $"api/voices/{voiceId}/sample");
        request.Headers.Range = new RangeHeaderValue(4, 11);
        using var range = await other.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, range.StatusCode);
        Assert.Equal(sample[4..12], await range.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await other.DeleteAsync($"api/voices/{voiceId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"api/voices/{voiceId}/sample")).StatusCode);
    }

    [Fact]
    public async Task Requests_are_counted_together_and_allowed_without_redis()
    {
        await using var first = CreateCopy(expensivePerMinute: 3);
        await using var second = CreateCopy(expensivePerMinute: 3);
        HttpClient[] clients = [first.CreateClient(), second.CreateClient()];

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
        {
            statuses.Add((await clients[i % 2].PostAsync("api/session", null)).StatusCode);
        }

        Assert.Equal([.. Enumerable.Repeat(HttpStatusCode.OK, 3), .. Enumerable.Repeat(HttpStatusCode.TooManyRequests, 3)],
            statuses);

        await _redis.StopAsync();
        Assert.Equal(HttpStatusCode.OK, (await clients[0].PostAsync("api/session", null)).StatusCode);
    }

    private WebApplicationFactory<Program> CreateCopy(int expensivePerMinute = 1000) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
            builder.UseSetting("RateLimits:ExpensivePerMinute", expensivePerMinute.ToString());
            builder.UseSetting(
                "Storage:S3:ServiceUrl", $"http://{_storage.Hostname}:{_storage.GetMappedPublicPort(7070)}");
            builder.UseSetting("Storage:S3:Bucket", Bucket);
            builder.UseSetting("Storage:S3:Region", "us-east-1");
            builder.UseSetting("Storage:S3:AccessKey", "access");
            builder.UseSetting("Storage:S3:SecretKey", "secret-key");
        });
}
