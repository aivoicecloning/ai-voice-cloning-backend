using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public interface ISupportCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}
