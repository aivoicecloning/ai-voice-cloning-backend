namespace VoiceCloning.Application.Speech;

public interface ISpeechQueue
{
    Task EnqueueAsync(Guid jobId, CancellationToken ct);

    /// <summary>Whether no message waits for a free worker.</summary>
    Task<bool> IsEmptyAsync(CancellationToken ct);
}
