using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface IProjectLookup
{
    Task<Project> GetAsync(Guid id, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<ProjectText>> GetTextsAsync(Guid id, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<ProjectText>> FindTextsAsync(
        Guid id, Guid userId, IReadOnlyList<Guid> textIds, CancellationToken ct);
}
