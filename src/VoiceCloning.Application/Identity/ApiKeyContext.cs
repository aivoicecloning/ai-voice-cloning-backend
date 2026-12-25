using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface ICurrentApiKey
{
    ApiKey? Key { get; }
}

public interface IApiKeyContextWriter
{
    void Set(ApiKey key);
}

/// <summary>Written only by bearer authentication. Cookie and background scopes have no key.</summary>
internal sealed class ApiKeyContext : ICurrentApiKey, IApiKeyContextWriter
{
    public ApiKey? Key { get; private set; }

    public void Set(ApiKey key) => Key = key;
}
