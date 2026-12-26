using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechDispatchRepository
{
    /// <summary>Jobs left in the given state since before the moment, oldest first.</summary>
    Task<IReadOnlyList<SpeechJob>> ListStaleAsync(
        SpeechJobStatus status, DateTimeOffset updatedBefore, int limit, CancellationToken ct);

    /// <summary>Queued jobs whose message still has to be sent, untouched since before the moment, oldest first.</summary>
    Task<IReadOnlyList<SpeechJob>> ListUnpublishedAsync(DateTimeOffset updatedBefore, int limit, CancellationToken ct);

    /// <summary>Queued jobs of a lane whose message was sent before the moment, oldest first.</summary>
    Task<IReadOnlyList<SpeechJob>> ListPublishedAsync(
        SpeechLane lane, DateTimeOffset publishedBefore, int limit, CancellationToken ct);

    /// <summary>Returns false when the job has been started or published by somebody else since it was read.</summary>
    Task<bool> TryMarkPublishedAsync(SpeechJob job, DateTimeOffset now, CancellationToken ct);

    Task MarkUnpublishedAsync(Guid id, CancellationToken ct);
}
