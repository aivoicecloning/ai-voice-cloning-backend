using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IApiKeyContextWriter
{
    void Set(ApiKey key);
}
