using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface ITelegramTokenVerifier
{
    /// <summary>Returns null when the token is not valid for this application.</summary>
    Task<TelegramIdentity?> VerifyAsync(string idToken, CancellationToken ct);
}
