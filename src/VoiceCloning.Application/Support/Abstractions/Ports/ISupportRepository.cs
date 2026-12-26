using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public interface ISupportRepository
{
    void Add(SupportMessage message);
    void Remove(SupportMessage message);
    Task<SupportMessage?> FindAsync(Guid id, CancellationToken ct);
    Task<int> CountSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct);
    Task<IReadOnlyList<SupportMessage>> ListOfAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<SupportMessage>> ListNewestAsync(int count, CancellationToken ct);
    Task<IReadOnlyList<SupportMessage>> ListUnannouncedAsync(int count, CancellationToken ct);
}
