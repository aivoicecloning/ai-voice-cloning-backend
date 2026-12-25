using System.Security.Cryptography;
using System.Text;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

/// <summary>Set only by the bearer authentication scheme, never by browser cookies or a client-supplied ID.</summary>
public sealed class ApiKeyContext
{
    public ApiKey? Key { get; set; }
}

public interface IApiKeyRepository
{
    Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct);
    Task<bool> TryAddAsync(ApiKey key, int limit, CancellationToken ct);
    Task<ApiKey?> FindAsync(string digest, CancellationToken ct);
    Task<ApiKey?> FindByIdAsync(Guid id, CancellationToken ct);
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct);
}

public sealed class ApiKeyService(IApiKeyRepository keys, TimeProvider clock)
{
    private const string Prefix = "avc_";
    private const int SecretBytes = 32;

    public Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct) => keys.ListAsync(userId, ct);

    public async Task<(ApiKey Key, string Secret)> IssueAsync(
        Guid userId, string name, bool canCreate, bool canReadLibrary, bool canManage, long? tokenLimit,
        string? webhookUrl, CancellationToken ct)
    {
        webhookUrl = string.IsNullOrWhiteSpace(webhookUrl) ? null : webhookUrl.Trim();
        if (webhookUrl != null && (!canCreate || !IsWebhookAddress(webhookUrl)))
        {
            throw AppException.Validation("webhook_invalid", "Use a public HTTPS endpoint on port 443.");
        }

        var secret = Prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SecretBytes));
        var key = ApiKey.Create(userId, name.Trim(), secret[..12], Digest(secret), canCreate, clock.GetUtcNow(),
            canReadLibrary || canManage, canManage, tokenLimit, webhookUrl);
        if (!await keys.TryAddAsync(key, 10, ct))
        {
            throw new AppException(ErrorKind.Conflict, "api_key_limit", "Revoke an unused key first.");
        }

        return (key, secret);
    }

    public static bool IsWebhookAddress(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.Port == 443 && uri.HostNameType == UriHostNameType.Dns && uri.Host.Contains('.') &&
        !uri.IsLoopback && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 && uri.Query.Length == 0;

    // A separate, domain-specific secret for the receiver. It cannot be used to authenticate to the API.
    public static string SigningSecret(ApiKey key) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Convert.FromHexString(key.Digest), "api-webhook-v1"u8));

    public async Task RevokeAsync(Guid userId, Guid id, CancellationToken ct)
    {
        if (!await keys.DeleteAsync(userId, id, ct))
        {
            throw AppException.NotFound("API key");
        }
    }

    public async Task<ApiKey?> AuthenticateAsync(string secret, CancellationToken ct) =>
        secret.Length == Prefix.Length + SecretBytes * 2 && secret.StartsWith(Prefix, StringComparison.Ordinal)
            ? await keys.FindAsync(Digest(secret), ct)
            : null;

    private static string Digest(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
