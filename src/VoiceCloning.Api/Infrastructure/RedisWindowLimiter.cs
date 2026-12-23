using System.Threading.RateLimiting;
using StackExchange.Redis;

namespace VoiceCloning.Api.Infrastructure;

/// <summary>
/// Allows a number of requests per window, counted by all copies of the API together. Without Redis every request is
/// allowed: a broken counter must not close the website.
/// </summary>
internal sealed class RedisWindowLimiter(
    IConnectionMultiplexer redis, string key, int permitLimit, TimeSpan window, ILogger<RedisWindowLimiter> logger)
    : RateLimiter
{
    private const string Count =
        """
        local count = redis.call('INCRBY', KEYS[1], ARGV[1])
        if count == tonumber(ARGV[1]) then redis.call('PEXPIRE', KEYS[1], ARGV[2]) end
        return count
        """;

    private static readonly Lease Allowed = new(true);
    private static readonly Lease Rejected = new(false);

    private long _lastUsed = Environment.TickCount64;

    /// <summary>Lets the framework forget the visitors who have left.</summary>
    public override TimeSpan? IdleDuration =>
        TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref _lastUsed));

    public static IConnectionMultiplexer Connect(string address)
    {
        var options = ConfigurationOptions.Parse(address);
        options.AbortOnConnectFail = false;
        options.ConnectTimeout = 2000;
        options.AsyncTimeout = 1000;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        return ConnectionMultiplexer.Connect(options);
    }

    public override RateLimiterStatistics? GetStatistics() => null;

    /// <summary>The framework asks here first and then calls the asynchronous method, which can wait for Redis.</summary>
    protected override RateLimitLease AttemptAcquireCore(int permitCount) => Rejected;

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken ct)
    {
        Interlocked.Exchange(ref _lastUsed, Environment.TickCount64);
        try
        {
            var count = (long)await redis.GetDatabase().ScriptEvaluateAsync(
                Count, [key], [permitCount, (long)window.TotalMilliseconds]);
            return count <= permitLimit ? Allowed : Rejected;
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            logger.LogWarning("Requests are not limited, Redis does not answer: {Reason}", exception.Message);
            return Allowed;
        }
    }

    private sealed class Lease(bool isAcquired) : RateLimitLease
    {
        public override bool IsAcquired => isAcquired;
        public override IEnumerable<string> MetadataNames => [];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = null;
            return false;
        }
    }
}
