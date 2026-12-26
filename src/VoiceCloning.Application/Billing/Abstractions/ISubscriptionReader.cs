namespace VoiceCloning.Application.Billing;

public interface ISubscriptionReader
{
    Task<SubscriptionView?> FindAsync(Guid userId, CancellationToken ct);
}
