namespace VoiceCloning.Application.Gateway;

/// <summary>Keeps the supported languages in memory, because they change only when the gateway is redeployed.</summary>
public sealed class LanguageCatalog(IVoiceGateway gateway, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private (IReadOnlyList<string> Languages, DateTimeOffset ExpiresAt)? _cached;

    public async Task<IReadOnlyList<string>> GetAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (_cached is { } cached && cached.ExpiresAt > now)
        {
            return cached.Languages;
        }

        var capabilities = await gateway.GetCapabilitiesAsync(ct);
        _cached = (capabilities.Languages, now + Lifetime);
        return capabilities.Languages;
    }
}
