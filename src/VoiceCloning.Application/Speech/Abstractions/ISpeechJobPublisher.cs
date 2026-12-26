using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobPublisher
{
    Task PublishAsync(SpeechJob job, CancellationToken ct);
}
