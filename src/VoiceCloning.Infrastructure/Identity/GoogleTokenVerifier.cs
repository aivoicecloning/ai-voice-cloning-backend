using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Identity;

namespace VoiceCloning.Infrastructure.Identity;

public sealed class GoogleOptions
{
    public const string Section = "Google";

    public string ClientId { get; init; } = "";
}

internal sealed class GoogleTokenVerifier(IOptions<GoogleOptions> options, ILogger<GoogleTokenVerifier> logger)
    : IGoogleTokenVerifier
{
    public async Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken ct)
    {
        if (options.Value.ClientId.Length == 0)
        {
            logger.LogWarning("Google sign-in was requested, but Google:ClientId is not configured");
            return null;
        }

        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(
                idToken, new GoogleJsonWebSignature.ValidationSettings { Audience = [options.Value.ClientId] });
            return payload.EmailVerified ? new GoogleIdentity(payload.Subject, payload.Email, payload.Name) : null;
        }
        catch (InvalidJwtException exception)
        {
            logger.LogInformation("Rejected a Google token: {Reason}", exception.Message);
            return null;
        }
    }
}
