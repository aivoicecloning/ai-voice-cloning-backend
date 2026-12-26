using System.Security.Cryptography;
using System.Text;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IApiKeyService
{
    Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct);
    Task<(ApiKey Key, string Secret)> IssueAsync(
        Guid userId, string name, bool canCreate, bool canReadLibrary, bool canManage, long? tokenLimit,
        string? webhookUrl, CancellationToken ct);
    Task RevokeAsync(Guid userId, Guid id, CancellationToken ct);
}
