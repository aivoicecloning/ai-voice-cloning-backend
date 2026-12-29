namespace VoiceCloning.Domain.Speech;

/// <summary>
/// The last sign of life from the worker that makes a recording. It is kept apart from the job, because every change of
/// the job itself would look like somebody else's to that worker.
/// </summary>
public sealed class SpeechHeartbeat
{
    private SpeechHeartbeat() { }

    public Guid JobId { get; private set; }
    public DateTimeOffset SeenAt { get; private set; }
}
