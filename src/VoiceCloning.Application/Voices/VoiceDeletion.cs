using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceDeletion
{
    Task DeleteAsync(Guid voiceId, Guid userId, CancellationToken ct);
}

public interface IVoiceCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}

internal sealed class VoiceDeletion(
    IVoiceRepository voices, IFileStorage files, ITrainingCleanup trainings, IUnitOfWork unitOfWork) : IVoiceDeletion, IVoiceCleanup
{
    public async Task DeleteAsync(Guid voiceId, Guid userId, CancellationToken ct)
    {
        var voice = await voices.FindAsync(voiceId, ct);
        if (voice is null || voice.OwnerId != userId)
        {
            throw AppException.NotFound("Voice");
        }

        await DeleteAsync(voice, ct);
    }

    public async Task DeleteAllAsync(Guid userId, CancellationToken ct)
    {
        foreach (var voice in await voices.ListOwnedAsync(userId, ct))
        {
            await DeleteAsync(voice, ct);
        }
    }

    private async Task DeleteAsync(Voice voice, CancellationToken ct)
    {
        await trainings.DeleteAllAsync(voice, ct);
        await files.DeleteAsync(voice.SampleKey, ct);
        voices.Remove(voice);
        await unitOfWork.SaveChangesAsync(ct);
    }
}
