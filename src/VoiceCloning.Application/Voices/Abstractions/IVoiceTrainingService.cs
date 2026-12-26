using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceTrainingService
{
    Task<VoiceTrainingState> GetAsync(Guid voiceId, Guid userId, bool isUnlimited, CancellationToken ct);
    Task<VoiceTraining> StartAsync(
        Guid voiceId, Guid userId, Stream recording, bool consentConfirmed, bool isUnlimited, CancellationToken ct);
    Task CancelAsync(Guid voiceId, Guid userId, CancellationToken ct);
}
