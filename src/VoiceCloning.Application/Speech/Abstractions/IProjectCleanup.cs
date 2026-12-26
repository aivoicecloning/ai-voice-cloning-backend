namespace VoiceCloning.Application.Speech;

public interface IProjectCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}
