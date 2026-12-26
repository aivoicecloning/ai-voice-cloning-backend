namespace VoiceCloning.Application.Voices;

public interface IVoiceCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}
