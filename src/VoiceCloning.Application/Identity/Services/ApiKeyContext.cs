using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

/// <summary>Written only by bearer authentication. Cookie and background scopes have no key.</summary>
internal sealed class ApiKeyContext : ICurrentApiKey, IApiKeyContextWriter
{
    public ApiKey? Key { get; private set; }

    public void Set(ApiKey key) => Key = key;
}
