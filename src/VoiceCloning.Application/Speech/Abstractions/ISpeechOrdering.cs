using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechOrdering
{
    Task<SpeechJob> CreateAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}
