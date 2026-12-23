using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;

namespace VoiceCloning.Infrastructure.Identity;

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    public string ClientId { get; init; } = "";
}

internal sealed class TelegramTokenVerifier(
    IHttpClientFactory clients, IOptions<TelegramOptions> options, TimeProvider clock,
    ILogger<TelegramTokenVerifier> logger) : ITelegramTokenVerifier
{
    public const string ClientName = "telegram";
    private const string Issuer = "https://oauth.telegram.org";
    private const string KeysUrl = $"{Issuer}/.well-known/jwks.json";

    private static readonly TimeSpan MaxTokenAge = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan KeysLifetime = TimeSpan.FromDays(1);

    /// <summary>Tokens with made-up keys must not cause a request to Telegram each.</summary>
    private static readonly TimeSpan MinRefreshInterval = TimeSpan.FromMinutes(1);

    private readonly JsonWebTokenHandler _handler = new();
    private volatile CachedKeys? _cachedKeys;

    public async Task<TelegramIdentity?> VerifyAsync(string idToken, CancellationToken ct)
    {
        if (options.Value.ClientId.Length == 0)
        {
            logger.LogWarning("Telegram sign-in was requested, but Telegram:ClientId is not configured");
            return null;
        }

        var result = await ValidateAsync(idToken, await GetKeysAsync(KeysLifetime, ct));
        if (result.Exception is SecurityTokenSignatureKeyNotFoundException)
        {
            result = await ValidateAsync(idToken, await GetKeysAsync(MinRefreshInterval, ct));
        }

        if (!result.IsValid)
        {
            logger.LogInformation("Rejected a Telegram token: {Reason}", result.Exception.Message);
            return null;
        }

        var token = (JsonWebToken)result.SecurityToken;
        if (clock.GetUtcNow() - token.IssuedAt > MaxTokenAge)
        {
            logger.LogInformation("Rejected a Telegram token issued at {IssuedAt}", token.IssuedAt);
            return null;
        }

        if (!token.TryGetPayloadValue("id", out long id))
        {
            logger.LogWarning("Rejected a Telegram token without a user id");
            return null;
        }

        return new TelegramIdentity(id, token.TryGetPayloadValue("name", out string name) ? name : null);
    }

    private Task<TokenValidationResult> ValidateAsync(string idToken, IEnumerable<SecurityKey> keys) =>
        _handler.ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = options.Value.ClientId,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256, SecurityAlgorithms.EcdsaSha256],
            IssuerSigningKeys = keys,
            ClockSkew = TimeSpan.FromMinutes(1),
        });

    private async Task<IEnumerable<SecurityKey>> GetKeysAsync(TimeSpan maxAge, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (_cachedKeys is { } cached && now - cached.LoadedAt < maxAge)
        {
            return cached.Keys;
        }

        var keys = await LoadKeysAsync(ct);
        _cachedKeys = new CachedKeys(keys, now);
        return keys;
    }

    private async Task<IEnumerable<SecurityKey>> LoadKeysAsync(CancellationToken ct)
    {
        try
        {
            return JsonWebKeySet.Create(await clients.CreateClient(ClientName).GetStringAsync(KeysUrl, ct)).Keys;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or ArgumentException
            || (exception is OperationCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Could not load the keys of Telegram");
            throw new AppException(ErrorKind.Unavailable, "service_unavailable", "Try again later.");
        }
    }

    private sealed record CachedKeys(IEnumerable<SecurityKey> Keys, DateTimeOffset LoadedAt);
}
