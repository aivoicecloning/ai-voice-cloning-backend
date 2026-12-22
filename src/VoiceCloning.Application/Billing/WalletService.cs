using Microsoft.Extensions.Options;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <summary>One token pays for one character of text.</summary>
public sealed class WalletService(IWalletRepository wallets, IOptions<BillingOptions> options, TimeProvider clock)
{
    public Task<int> GetBalanceAsync(Guid userId, CancellationToken ct) => wallets.GetBalanceAsync(userId, ct);

    public Task GrantBonusAsync(Guid userId, LedgerEntryType bonus, CancellationToken ct)
    {
        var amount = bonus switch
        {
            LedgerEntryType.GuestBonus => options.Value.GuestBonus,
            LedgerEntryType.SignUpBonus => options.Value.SignUpBonus,
            _ => throw new ArgumentOutOfRangeException(nameof(bonus), bonus, "Not a bonus."),
        };
        return ApplyAsync(userId, bonus, userId, amount, ct);
    }

    public Task CreditPurchaseAsync(PaymentOrder order, CancellationToken ct) =>
        ApplyAsync(order.UserId, LedgerEntryType.Purchase, order.Id, order.Tokens, ct);

    public async Task<bool> TryChargeAsync(Guid userId, Guid jobId, int tokens, CancellationToken ct) =>
        await ApplyAsync(userId, LedgerEntryType.SpeechCharge, jobId, -tokens, ct) != LedgerResult.InsufficientFunds;

    public Task RefundAsync(Guid userId, Guid jobId, int tokens, CancellationToken ct) =>
        ApplyAsync(userId, LedgerEntryType.SpeechRefund, jobId, tokens, ct);

    private Task<LedgerResult> ApplyAsync(
        Guid userId, LedgerEntryType type, Guid referenceId, int amount, CancellationToken ct) =>
        wallets.ApplyAsync(new LedgerEntry(userId, type, referenceId, amount, clock.GetUtcNow()), ct);
}
