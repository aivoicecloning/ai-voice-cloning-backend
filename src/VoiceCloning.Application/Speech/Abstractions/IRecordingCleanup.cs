namespace VoiceCloning.Application.Speech;

public interface IRecordingCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}
