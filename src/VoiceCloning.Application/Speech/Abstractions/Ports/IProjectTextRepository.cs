using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IProjectTextRepository
{
    /// <summary>In the order they were added.</summary>
    Task<IReadOnlyList<ProjectText>> ListTextsAsync(Guid projectId, CancellationToken ct);
    Task<ProjectText?> FindTextAsync(Guid projectId, Guid textId, CancellationToken ct);

    /// <summary>The latest text with exactly these words.</summary>
    Task<ProjectText?> FindTextAsync(Guid projectId, string text, CancellationToken ct);
    void AddText(ProjectText text);
    void RemoveText(ProjectText text);
}
