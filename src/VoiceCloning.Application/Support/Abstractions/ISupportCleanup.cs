namespace VoiceCloning.Application.Support;

public interface ISupportCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}
