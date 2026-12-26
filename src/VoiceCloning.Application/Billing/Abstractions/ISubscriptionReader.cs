using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface ISubscriptionReader
{
    Task<SubscriptionView?> FindAsync(Guid userId, CancellationToken ct);
}
