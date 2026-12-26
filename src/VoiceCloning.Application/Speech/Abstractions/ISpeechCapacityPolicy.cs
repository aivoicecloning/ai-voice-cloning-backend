using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechCapacityPolicy
{
    Task RequireFreeSlotAsync(Guid userId, CancellationToken ct);
}
