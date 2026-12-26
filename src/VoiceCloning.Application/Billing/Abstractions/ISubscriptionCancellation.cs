namespace VoiceCloning.Application.Billing;

public interface ISubscriptionCancellation
{
    Task CancelAsync(Guid userId, CancellationToken ct);
}
