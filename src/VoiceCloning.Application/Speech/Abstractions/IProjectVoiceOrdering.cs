using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IProjectVoiceOrdering
{
    Task<IReadOnlyList<SpeechJob>> VoiceTextsAsync(
        Guid id, Guid userId, VoiceTextsCommand command, CancellationToken ct);
}
