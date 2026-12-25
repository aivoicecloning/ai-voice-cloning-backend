namespace VoiceCloning.Application.Gateway;

public interface ILanguageCatalog
{
    Task<GatewayCapabilities> GetAsync(CancellationToken ct);
}

/// <summary>Keeps the supported languages in memory, because they change only when the gateway is redeployed.</summary>
internal sealed class LanguageCatalog(IGatewayCapabilities gateway, TimeProvider clock) : ILanguageCatalog, IDisposable
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private sealed record CacheEntry(GatewayCapabilities Capabilities, DateTimeOffset ExpiresAt);
    private readonly SemaphoreSlim _refresh = new(1, 1);
    private volatile CacheEntry? _cached;

    public void Dispose() => _refresh.Dispose();

    public async Task<GatewayCapabilities> GetAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (_cached is { } cached && cached.ExpiresAt > now)
        {
            return cached.Capabilities;
        }

        await _refresh.WaitAsync(ct);
        try
        {
            if (_cached is { } refreshed && refreshed.ExpiresAt > clock.GetUtcNow())
            {
                return refreshed.Capabilities;
            }

            var capabilities = await gateway.GetCapabilitiesAsync(ct);
            _cached = new CacheEntry(capabilities, clock.GetUtcNow() + Lifetime);
            return capabilities;
        }
        finally
        {
            _refresh.Release();
        }
    }
}
