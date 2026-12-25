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
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct);
}

public sealed class ApiKeyService(IApiKeyRepository keys, TimeProvider clock)
{
    private const string Prefix = "avc_";
    private const int SecretBytes = 32;

    public Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct) => keys.ListAsync(userId, ct);

    public async Task<(ApiKey Key, string Secret)> IssueAsync(
        Guid userId, string name, bool canCreate, CancellationToken ct)
    {
        var secret = Prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SecretBytes));
        var key = ApiKey.Create(userId, name.Trim(), secret[..12], Digest(secret), canCreate, clock.GetUtcNow());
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
