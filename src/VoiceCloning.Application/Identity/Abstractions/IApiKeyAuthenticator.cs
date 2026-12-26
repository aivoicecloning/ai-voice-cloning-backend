using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IApiKeyAuthenticator
{
    Task<ApiKey?> AuthenticateAsync(string secret, CancellationToken ct);
}
