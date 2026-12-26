using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceRepository
{
    Task<Voice?> FindAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Voice>> ListAvailableAsync(Guid? userId, string? language, CancellationToken ct);
    Task<IReadOnlyList<Voice>> ListOwnedAsync(Guid ownerId, CancellationToken ct);
    Task<int> CountOwnedAsync(Guid ownerId, CancellationToken ct);
    void Add(Voice voice);
    void Remove(Voice voice);
}
