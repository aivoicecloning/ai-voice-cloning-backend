using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IPaymentOrderRepository
{
    Task<PaymentOrder?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Packages of single purchases that are paid and not refunded completely.</summary>
    Task<IReadOnlyList<string>> ListPurchasedPackagesAsync(Guid userId, CancellationToken ct);

    /// <summary>The newest first.</summary>
    Task<IReadOnlyList<PaymentOrder>> ListPaidSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct);

    /// <summary>Paid orders whose buyers have not been told by email yet.</summary>
    Task<IReadOnlyList<PaymentOrder>> ListUnconfirmedAsync(int count, CancellationToken ct);

    Task<IReadOnlyList<PaymentOrder>> ListUnconfirmedWithdrawalsAsync(int count, CancellationToken ct);

    void Add(PaymentOrder order);
}
