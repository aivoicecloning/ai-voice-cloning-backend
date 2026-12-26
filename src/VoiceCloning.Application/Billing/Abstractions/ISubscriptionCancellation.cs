using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface ISubscriptionCancellation
{
    Task CancelAsync(Guid userId, CancellationToken ct);
}
