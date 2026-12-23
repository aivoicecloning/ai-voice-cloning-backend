using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobRepository
{
    Task<SpeechJob?> FindAsync(Guid id, CancellationToken ct);
    Task<Page<SpeechJob>> ListAsync(
        Guid userId, Guid? projectId, Guid? textId, string? search, int skip, int take, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListAllAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListByProjectAsync(Guid projectId, CancellationToken ct);
    Task<IReadOnlyList<SpeechJob>> ListByTextsAsync(IReadOnlyCollection<Guid> textIds, CancellationToken ct);

    /// <summary>The recordings of a project without their words, oldest first.</summary>
    Task<IReadOnlyList<SpeechJobSummary>> ListSummariesAsync(Guid projectId, CancellationToken ct);
    Task<int> CountActiveAsync(Guid userId, CancellationToken ct);

    /// <summary>Jobs left in the given state since before the moment, oldest first.</summary>
    Task<IReadOnlyList<SpeechJob>> ListStaleAsync(
        SpeechJobStatus status, DateTimeOffset updatedBefore, int limit, CancellationToken ct);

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
    Task<IReadOnlyList<Project>> ListAsync(Guid userId, CancellationToken ct);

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

/// <summary>Raised when another worker changed the job first.</summary>
public sealed class ConcurrentUpdateException(Exception inner) : Exception("The record was changed concurrently.", inner);

public interface ISpeechQueue
{
    Task EnqueueAsync(Guid jobId, CancellationToken ct);
}
