using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

internal interface ITrainingCleanup
{
    Task DeleteAllAsync(Voice voice, CancellationToken ct);
    Task StopAsync(VoiceTraining training, CancellationToken ct);
}
