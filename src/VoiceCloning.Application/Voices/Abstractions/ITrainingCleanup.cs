using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

internal interface ITrainingCleanup
{
    Task DeleteAllAsync(Voice voice, CancellationToken ct);
    Task StopAsync(VoiceTraining training, CancellationToken ct);
}
