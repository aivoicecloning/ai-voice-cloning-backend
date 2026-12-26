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
