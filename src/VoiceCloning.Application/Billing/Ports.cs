using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IWalletRepository
{
    Task<int> GetBalanceAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Records the entry and moves the balance in one transaction.
    /// </summary>
    Task<LedgerResult> ApplyAsync(LedgerEntry entry, CancellationToken ct);

    Task DeleteAsync(Guid userId, CancellationToken ct);
}

public enum LedgerResult
{
    Applied,
    AlreadyApplied,
    InsufficientFunds,
}

public interface IPaymentOrderRepository
{
    Task<PaymentOrder?> FindAsync(Guid id, CancellationToken ct);
    void Add(PaymentOrder order);
}

/// <summary>A payment system. Implementations only start a payment; confirmation arrives separately.</summary>
public interface IPaymentProvider
{
    Task<Uri> CreateCheckoutAsync(PaymentOrder order, Uri returnUrl, CancellationToken ct);
}
