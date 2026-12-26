using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Voices;

public interface IVoiceOwnership
{
    Task TransferAllAsync(Guid fromUserId, Guid toUserId, CancellationToken ct);
}
