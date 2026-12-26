using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceTrainingRepository
{
    Task<IReadOnlyList<Guid>> ActiveVoiceIdsAsync(Guid userId, CancellationToken ct);
    Task<VoiceTraining?> FindLatestAsync(Guid voiceId, CancellationToken ct);
    Task<IReadOnlyList<VoiceTraining>> ListAsync(Guid voiceId, CancellationToken ct);
    Task<IReadOnlyList<VoiceTraining>> ListUnfinishedAsync(CancellationToken ct);

    /// <summary>Failed and cancelled ones do not count.</summary>
    Task<int> CountAsync(Guid userId, DateTimeOffset since, CancellationToken ct);

    Task<bool> TryAddWithinQuotaAsync(VoiceTraining training, int limit, DateTimeOffset since, CancellationToken ct);
    void Remove(VoiceTraining training);
}
