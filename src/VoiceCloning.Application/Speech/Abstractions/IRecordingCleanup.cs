using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IRecordingCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}
