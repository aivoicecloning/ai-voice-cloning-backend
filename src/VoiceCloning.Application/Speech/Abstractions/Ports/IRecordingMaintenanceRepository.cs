using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IRecordingMaintenanceRepository
{
    Task<IReadOnlyList<SpeechJob>> ListAllAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListByProjectAsync(Guid projectId, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListByTextsAsync(IReadOnlyCollection<Guid> textIds, CancellationToken ct);
    void Remove(SpeechJob job);
}
