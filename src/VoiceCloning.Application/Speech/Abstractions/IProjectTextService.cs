using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IProjectTextService
{
    Task<ProjectText> AddTextAsync(Guid id, Guid userId, string text, CancellationToken ct);
    Task<IReadOnlyList<TextWithRecordings>> ListTextsAsync(Guid id, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<TextWithRecordings>> ListWaitingTextsAsync(
        Guid id, Guid userId, CancellationToken ct);
    Task<ProjectText> ChangeTextAsync(
        Guid id, Guid textId, Guid userId, string text, CancellationToken ct);
    Task<ProjectText> RenameTextAsync(
        Guid id, Guid textId, Guid userId, string name, CancellationToken ct);
    Task DeleteTextAsync(Guid id, Guid textId, Guid userId, CancellationToken ct);
    Task<ProjectText> MergeTextsAsync(
        Guid id, Guid userId, IReadOnlyList<Guid> textIds, CancellationToken ct);
}
