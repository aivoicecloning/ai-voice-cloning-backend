using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IWalletRepository : IWalletCleanup
{
    /// <summary>With the tokens that subscriptions give in this month.</summary>
    Task<int> GetBalanceAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Records the entry and moves the balance in one transaction.
    /// </summary>
    Task<LedgerResult> ApplyAsync(LedgerEntry entry, CancellationToken ct);

    /// <summary>
    /// Takes tokens of a refunded order back until <paramref name="totalTokens"/> of them have been returned, but never
    /// more than the person still has. Repeating the same refund changes nothing.
    /// </summary>
    /// <returns>How many tokens were taken.</returns>
    Task<int> TakeBackAsync(PaymentOrder order, Guid refundId, int totalTokens, DateTimeOffset now, CancellationToken ct);

    /// <summary>Takes tokens of the subscriptions first, because they expire.</summary>
    Task<LedgerResult> ChargeAsync(Guid userId, Guid jobId, int tokens, Guid? apiKeyId, CancellationToken ct);

    /// <summary>Returns the tokens of a charge to where they were taken from.</summary>
    Task RefundAsync(Guid userId, Guid jobId, Guid? apiKeyId, CancellationToken ct);
}
