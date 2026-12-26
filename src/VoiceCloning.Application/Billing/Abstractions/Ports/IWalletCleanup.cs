using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IWalletCleanup
{
    Task DeleteAsync(Guid userId, CancellationToken ct);
}
