using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IGoogleTokenVerifier
{
    /// <summary>Returns null when the token is not valid for this application.</summary>
    Task<GoogleIdentity?> VerifyIdTokenAsync(string idToken, CancellationToken ct);

    /// <summary>Returns null when the token is not valid for this application.</summary>
    Task<GoogleIdentity?> VerifyAccessTokenAsync(string accessToken, CancellationToken ct);
}
