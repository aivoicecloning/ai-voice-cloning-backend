using Microsoft.Extensions.Options;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface ISpeechBilling
{
    Task<LedgerResult> ChargeAsync(
        Guid userId, Guid jobId, int tokens, Guid? apiKeyId, CancellationToken ct);
    Task RefundAsync(Guid userId, Guid jobId, Guid? apiKeyId, CancellationToken ct);
}
