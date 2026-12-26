using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechQueue
{
    Task EnqueueAsync(SpeechLane lane, Guid jobId, CancellationToken ct);

    /// <summary>Whether no message waits for a free worker.</summary>
    Task<bool> IsEmptyAsync(SpeechLane lane, CancellationToken ct);
}
