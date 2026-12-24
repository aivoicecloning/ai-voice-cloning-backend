using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;

namespace VoiceCloning.Infrastructure.Identity;

public sealed class GoogleOptions
{
    public const string Section = "Google";

    public string ClientId { get; init; } = "";
}

internal sealed class GoogleTokenVerifier(
    IHttpClientFactory clients, IOptions<GoogleOptions> options, ILogger<GoogleTokenVerifier> logger)
    : IGoogleTokenVerifier
{
    public const string ClientName = "google";
    private const string TokenUrl = "https://oauth2.googleapis.com/tokeninfo";
    private const string UserUrl = "https://openidconnect.googleapis.com/v1/userinfo";

    public async Task<GoogleIdentity?> VerifyIdTokenAsync(string idToken, CancellationToken ct)
    {
        if (!IsConfigured())
        {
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

    /// <summary>
    /// Only Google can read an access token. It has to be given to this application, because any other site gets such
    /// tokens of its visitors too.
    /// </summary>
    public async Task<GoogleIdentity?> VerifyAccessTokenAsync(string accessToken, CancellationToken ct)
    {
        if (!IsConfigured())
        {
            return null;
        }

        using var aboutToken = new HttpRequestMessage(HttpMethod.Post, TokenUrl);
        aboutToken.Content = new FormUrlEncodedContent([new("access_token", accessToken)]);
        var token = await AskAsync<TokenInfo>(aboutToken, ct);
        if (token?.Audience != options.Value.ClientId)
        {
            logger.LogInformation("Rejected a Google access token given to {Audience}", token?.Audience);
            return null;
        }

        using var aboutUser = new HttpRequestMessage(HttpMethod.Get, UserUrl);
        aboutUser.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var user = await AskAsync<UserInfo>(aboutUser, ct);
        return user is { Email: not null, IsEmailVerified: true }
            ? new GoogleIdentity(user.Subject, user.Email, user.Name)
            : null;
    }

    private bool IsConfigured()
    {
        if (options.Value.ClientId.Length > 0)
        {
            return true;
        }

        logger.LogWarning("Google sign-in was requested, but Google:ClientId is not configured");
        return false;
    }

    /// <summary>Returns null when Google does not recognize the token.</summary>
    private async Task<T?> AskAsync<T>(HttpRequestMessage request, CancellationToken ct)
        where T : class
    {
        try
        {
            using var response = await clients.CreateClient(ClientName).SendAsync(request, ct);
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(ct);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Could not ask Google about an access token");
            throw new AppException(ErrorKind.Unavailable, "service_unavailable", "Try again later.");
        }
    }

    private sealed record TokenInfo([property: JsonPropertyName("aud")] string? Audience);

    private sealed record UserInfo(
        [property: JsonPropertyName("sub")] string Subject, string? Email, string? Name,
        [property: JsonPropertyName("email_verified")] JsonElement EmailVerified)
    {
        /// <summary>Google writes it both as true and as "true".</summary>
        public bool IsEmailVerified => bool.TryParse(EmailVerified.ToString(), out var isVerified) && isVerified;
    }
}
