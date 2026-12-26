using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IRecordingManagement
{
    Task<SpeechJob> RenameAsync(Guid jobId, Guid userId, string name, CancellationToken ct);
    Task DeleteAsync(Guid jobId, Guid userId, CancellationToken ct);
}
