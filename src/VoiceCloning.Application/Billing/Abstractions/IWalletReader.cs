namespace VoiceCloning.Application.Billing;

public interface IWalletReader
{
    Task<int> GetBalanceAsync(Guid userId, CancellationToken ct);
}
