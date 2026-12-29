namespace VoiceCloning.Application.Speech;

public interface ISpeechHeartbeat
{
    /// <summary>Says that a worker is still making these recordings. Those that are not running any more are ignored.</summary>
    Task MarkAliveAsync(IReadOnlyCollection<Guid> jobIds, DateTimeOffset now, CancellationToken ct);
}
