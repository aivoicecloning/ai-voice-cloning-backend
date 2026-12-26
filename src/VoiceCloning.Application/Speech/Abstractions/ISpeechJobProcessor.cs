namespace VoiceCloning.Application.Speech;

public interface ISpeechJobProcessor
{
    Task ProcessAsync(Guid jobId, CancellationToken ct);
}
