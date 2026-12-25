using System.Security.Cryptography;
using System.Text;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IApiKeyRepository
{
    Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct);
    Task<bool> TryAddAsync(ApiKey key, int limit, CancellationToken ct);
    Task<ApiKey?> FindAsync(string digest, CancellationToken ct);
    Task<ApiKey?> FindByIdAsync(Guid id, CancellationToken ct);
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct);
}

public interface IApiKeyService
{
    Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct);
    Task<(ApiKey Key, string Secret)> IssueAsync(
        Guid userId, string name, bool canCreate, bool canReadLibrary, bool canManage, long? tokenLimit,
        string? webhookUrl, CancellationToken ct);
    Task RevokeAsync(Guid userId, Guid id, CancellationToken ct);
}

public interface IApiKeyAuthenticator
{
    Task<ApiKey?> AuthenticateAsync(string secret, CancellationToken ct);
}

internal sealed class ApiKeyService(IApiKeyRepository keys, TimeProvider clock) : IApiKeyService, IApiKeyAuthenticator
{
    private const string Prefix = "avc_";
    private const int SecretBytes = 32;

    public Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct) => keys.ListAsync(userId, ct);

    public async Task<(ApiKey Key, string Secret)> IssueAsync(
        Guid userId, string name, bool canCreate, bool canReadLibrary, bool canManage, long? tokenLimit,
        string? webhookUrl, CancellationToken ct)
    {
        webhookUrl = string.IsNullOrWhiteSpace(webhookUrl) ? null : webhookUrl.Trim();
        if (webhookUrl != null && (!canCreate || !WebhookPolicy.IsWebhookAddress(webhookUrl)))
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
