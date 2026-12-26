namespace VoiceCloning.Application.Voices;

public interface IVoiceDeletion
{
    Task DeleteAsync(Guid voiceId, Guid userId, CancellationToken ct);
}
