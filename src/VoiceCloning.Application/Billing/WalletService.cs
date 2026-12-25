using Microsoft.Extensions.Options;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IWalletReader
{
    Task<int> GetBalanceAsync(Guid userId, CancellationToken ct);
}

public interface ISignUpBonus
{
    Task GrantSignUpBonusAsync(Guid userId, CancellationToken ct);
}

public interface IPurchaseBilling
{
    Task CreditPurchaseAsync(PaymentOrder order, CancellationToken ct);
    Task<int> TakeBackPurchaseAsync(PaymentOrder order, OrderRefund refund, CancellationToken ct);
}

public interface ISpeechBilling
{
    Task<LedgerResult> ChargeAsync(
        Guid userId, Guid jobId, int tokens, Guid? apiKeyId, CancellationToken ct);
    Task RefundAsync(Guid userId, Guid jobId, Guid? apiKeyId, CancellationToken ct);
}

/// <summary>One token pays for one character of text.</summary>
internal sealed class WalletService(IWalletRepository wallets, IOptions<BillingOptions> options, TimeProvider clock)
    : IWalletReader, ISignUpBonus, IPurchaseBilling, ISpeechBilling
{
    public Task<int> GetBalanceAsync(Guid userId, CancellationToken ct) => wallets.GetBalanceAsync(userId, ct);

    public Task GrantSignUpBonusAsync(Guid userId, CancellationToken ct) =>
        ApplyAsync(userId, LedgerEntryType.SignUpBonus, userId, options.Value.SignUpBonus, ct);

    public Task CreditPurchaseAsync(PaymentOrder order, CancellationToken ct) =>
        ApplyAsync(order.UserId, LedgerEntryType.Purchase, order.Id, order.Tokens, ct);

    /// <summary>A partial refund takes back the same part of the tokens.</summary>
    public Task<int> TakeBackPurchaseAsync(PaymentOrder order, OrderRefund refund, CancellationToken ct)
    {
        var tokens = refund.TotalAmount is { } amount && amount < order.Price
            ? (int)(order.Tokens * amount / order.Price)
            : order.Tokens;
        return wallets.TakeBackAsync(order, refund.Id, tokens, clock.GetUtcNow(), ct);
    }

    public Task<LedgerResult> ChargeAsync(
        Guid userId, Guid jobId, int tokens, Guid? apiKeyId, CancellationToken ct) =>
        wallets.ChargeAsync(userId, jobId, tokens, apiKeyId, ct);

    public Task RefundAsync(Guid userId, Guid jobId, Guid? apiKeyId, CancellationToken ct) =>
        wallets.RefundAsync(userId, jobId, apiKeyId, ct);

    private Task<LedgerResult> ApplyAsync(
        Guid userId, LedgerEntryType type, Guid referenceId, int amount, CancellationToken ct) =>
        wallets.ApplyAsync(new LedgerEntry(userId, type, referenceId, amount, clock.GetUtcNow()), ct);
}
