using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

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
}
