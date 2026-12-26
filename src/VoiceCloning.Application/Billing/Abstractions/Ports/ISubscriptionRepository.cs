using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface ISubscriptionRepository
{
    Task<IReadOnlyList<Subscription>> GetActiveAsync(Guid userId, DateTimeOffset now, CancellationToken ct);

    /// <summary>With those whose paid time is over.</summary>
    Task<IReadOnlyList<Subscription>> GetNotCanceledAsync(Guid userId, CancellationToken ct);

    /// <summary>Adds the subscription, or extends it if it is already known.</summary>
    Task PayAsync(Subscription subscription, SubscriptionPayment payment, CancellationToken ct);

    /// <summary>Changes nothing if there is no such subscription. Nobody spends its tokens meanwhile.</summary>
    Task ChangeAsync(Guid id, Action<Subscription, DateTimeOffset> change, CancellationToken ct);
}
