using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IProjectService
{
    Task<IReadOnlyList<ProjectInList>> ListAsync(Guid userId, CancellationToken ct);
    Task<Project> CreateAsync(Guid userId, string name, CancellationToken ct);
    Task<Project> RenameAsync(Guid id, Guid userId, string name, CancellationToken ct);
    Task DeleteAsync(Guid id, Guid userId, CancellationToken ct);
}
