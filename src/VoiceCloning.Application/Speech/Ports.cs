using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobRepository
{
    Task<SpeechJob?> FindAsync(Guid id, CancellationToken ct);
    Task<Page<SpeechJob>> ListAsync(Guid userId, int skip, int take, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListAllAsync(Guid userId, CancellationToken ct);
    Task<int> CountActiveAsync(Guid userId, CancellationToken ct);

    /// <summary>Jobs left in the given state since before the moment, oldest first.</summary>
    Task<IReadOnlyList<SpeechJob>> ListStaleAsync(
        SpeechJobStatus status, DateTimeOffset updatedBefore, int limit, CancellationToken ct);

    void Add(SpeechJob job);
    void Remove(SpeechJob job);
}

/// <summary>Raised when another worker changed the job first.</summary>
public sealed class ConcurrentUpdateException(Exception inner) : Exception("The record was changed concurrently.", inner);

public interface ISpeechQueue
{
    Task EnqueueAsync(Guid jobId, CancellationToken ct);
}
