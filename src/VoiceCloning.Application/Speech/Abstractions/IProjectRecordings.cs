using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface IProjectRecordings
{
    Task DeleteProjectAsync(Guid projectId, CancellationToken ct);
    Task DeleteTextAsync(Guid textId, CancellationToken ct);
    Task MoveAsync(IReadOnlyCollection<Guid> textIds, ProjectText target, CancellationToken ct);
}
