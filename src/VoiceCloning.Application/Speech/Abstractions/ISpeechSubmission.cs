using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechSubmission
{
    Task<SpeechJob> OrderAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}
