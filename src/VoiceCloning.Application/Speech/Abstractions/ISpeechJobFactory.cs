using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechJobFactory
{
    Task<SpeechJob> PrepareAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}
