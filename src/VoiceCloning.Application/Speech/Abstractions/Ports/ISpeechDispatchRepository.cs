using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechDispatchRepository
{
    /// <summary>Running jobs whose worker has given no sign of life since the moment, oldest first.</summary>
    Task<IReadOnlyList<SpeechJob>> ListAbandonedAsync(DateTimeOffset silentSince, int limit, CancellationToken ct);

    /// <summary>Queued jobs whose message still has to be sent, untouched since before the moment, oldest first.</summary>
    Task<IReadOnlyList<SpeechJob>> ListUnpublishedAsync(DateTimeOffset updatedBefore, int limit, CancellationToken ct);

    /// <summary>Queued jobs whose message was sent before the moment, oldest first.</summary>
    Task<IReadOnlyList<SpeechJob>> ListPublishedAsync(DateTimeOffset publishedBefore, int limit, CancellationToken ct);

    /// <summary>Returns false when the job has been started or published by somebody else since it was read.</summary>
    Task<bool> TryMarkPublishedAsync(SpeechJob job, DateTimeOffset now, CancellationToken ct);

    Task MarkUnpublishedAsync(Guid id, CancellationToken ct);
}
