using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IPaymentOrderRepository
{
    Task<PaymentOrder?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Packages of single purchases that are paid and not refunded completely.</summary>
    Task<IReadOnlyList<string>> ListPurchasedPackagesAsync(Guid userId, CancellationToken ct);

    void Add(PaymentOrder order);
}
