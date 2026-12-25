using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceOwnership
{
    Task TransferAllAsync(Guid fromUserId, Guid toUserId, CancellationToken ct);
}

internal sealed class VoiceOwnership(IVoiceRepository voices, IUnitOfWork unitOfWork) : IVoiceOwnership
{
    public async Task TransferAllAsync(Guid fromUserId, Guid toUserId, CancellationToken ct)
    {
        foreach (var voice in await voices.ListOwnedAsync(fromUserId, ct))
        {
            voice.TransferTo(toUserId);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
