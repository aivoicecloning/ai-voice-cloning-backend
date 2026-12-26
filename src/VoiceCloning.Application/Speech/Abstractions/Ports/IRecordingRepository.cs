using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IRecordingRepository
{
    /// <summary>Together with its text.</summary>
    Task<SpeechJob?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Together with their texts.</summary>
    Task<Page<SpeechJob>> ListAsync(
        Guid userId, Guid? projectId, Guid? textId, string? search, int skip, int take, CancellationToken ct);

    /// <summary>Together with their texts. Those of other people are left out.</summary>
    Task<IReadOnlyList<SpeechJob>> ListAsync(Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>The recordings of a project without their words, oldest first.</summary>
    Task<IReadOnlyList<SpeechJobSummary>> ListSummariesAsync(Guid projectId, CancellationToken ct);
}
