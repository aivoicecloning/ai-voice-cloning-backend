using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobRepository
{
    /// <summary>Together with its text.</summary>
    Task<SpeechJob?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Together with their texts.</summary>
    Task<Page<SpeechJob>> ListAsync(
        Guid userId, Guid? projectId, Guid? textId, string? search, int skip, int take, CancellationToken ct);

    /// <summary>Together with their texts. Those of other people are left out.</summary>
    Task<IReadOnlyList<SpeechJob>> ListAsync(Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListAllAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListByProjectAsync(Guid projectId, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListByTextsAsync(IReadOnlyCollection<Guid> textIds, CancellationToken ct);

    /// <summary>The recordings of a project without their words, oldest first.</summary>
    Task<IReadOnlyList<SpeechJobSummary>> ListSummariesAsync(Guid projectId, CancellationToken ct);

    /// <summary>The number for a new recording of the text in the language.</summary>
    Task<int> GetNextNumberAsync(Guid textId, string language, CancellationToken ct);
    Task<int> CountActiveAsync(Guid userId, CancellationToken ct);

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

    void Add(SpeechJob job);
    void Remove(SpeechJob job);
}

/// <summary>Enough to show a recording in a list.</summary>
public sealed record SpeechJobSummary(
    Guid Id, Guid TextId, string VoiceName, string Language, SpeechJobStatus Status, DateTimeOffset CreatedAt);

public interface IProjectRepository
{
    Task<Project?> FindAsync(Guid id, Guid userId, CancellationToken ct);

    /// <summary>Creates the default project if the user has none yet.</summary>
    Task<Project> GetDefaultAsync(Guid userId, DateTimeOffset now, CancellationToken ct);

    /// <summary>The default project goes first, then the newest ones.</summary>
    Task<IReadOnlyList<ProjectInList>> ListAsync(Guid userId, CancellationToken ct);

    Task<int> CountAsync(Guid userId, CancellationToken ct);
    void Add(Project project);
    void Remove(Project project);
    Task DeleteAllAsync(Guid userId, CancellationToken ct);

    /// <summary>In the order they were added.</summary>
    Task<IReadOnlyList<ProjectText>> ListTextsAsync(Guid projectId, CancellationToken ct);
    Task<ProjectText?> FindTextAsync(Guid projectId, Guid textId, CancellationToken ct);

    /// <summary>The latest text with exactly these words.</summary>
    Task<ProjectText?> FindTextAsync(Guid projectId, string text, CancellationToken ct);
    void AddText(ProjectText text);
    void RemoveText(ProjectText text);
}

/// <param name="Version">Another one after every change of the texts or the recordings of the project.</param>
public sealed record ProjectInList(Project Project, long Version);

/// <summary>Raised when another worker changed the job first.</summary>
public sealed class ConcurrentUpdateException(Exception? inner = null) : Exception("The record was changed concurrently.", inner);

/// <summary>
/// Jobs that may only use our own engine wait separately from those that may use external services. Our engine can be
/// slow, and the others must not wait for it.
/// </summary>
public enum SpeechLane
{
    Own,
    External,
}

public interface ISpeechQueue
{
    Task EnqueueAsync(SpeechLane lane, Guid jobId, CancellationToken ct);

    /// <summary>Whether no message waits for a free worker.</summary>
    Task<bool> IsEmptyAsync(SpeechLane lane, CancellationToken ct);
}
