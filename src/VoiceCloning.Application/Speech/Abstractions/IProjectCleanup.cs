using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IProjectCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}
