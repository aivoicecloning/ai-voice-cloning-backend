using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IRecordingQueries
{
    Task<Page<SpeechJob>> ListAsync(
        Guid userId, Guid? projectId, Guid? textId, string? search, int skip, int take, CancellationToken ct);
    Task<Page<SpeechJob>> ListAsync(Guid userId, IReadOnlyList<Guid> ids, CancellationToken ct);
    Task<SpeechJob> GetAsync(Guid jobId, Guid userId, CancellationToken ct);
    Task<(Stream Content, string ContentType)> OpenAudioAsync(
        Guid jobId, Guid userId, CancellationToken ct);
}
