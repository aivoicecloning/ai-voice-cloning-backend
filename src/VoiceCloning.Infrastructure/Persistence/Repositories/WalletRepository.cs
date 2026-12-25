using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class WalletRepository(AppDbContext db, TimeProvider clock) : IWalletRepository
{
    public async Task<int> GetBalanceAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var bought = await db.Wallets.Where(w => w.UserId == userId).Select(w => w.Balance).FirstOrDefaultAsync(ct);
        var subscriptions = await db.Subscriptions.AsNoTracking()
            .Where(s => s.UserId == userId && s.PeriodEnd > now).ToListAsync(ct);
        return bought + subscriptions.Sum(s => s.GetTokens(now));
    }

    public async Task<LedgerResult> ChargeAsync(Guid userId, Guid jobId, int tokens, Guid? apiKeyId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        if (!await AddEntryAsync(userId, LedgerEntryType.SpeechCharge, jobId, now, ct))
        {
            return LedgerResult.AlreadyApplied;
        }

        if (apiKeyId is { } keyId && !await TryChargeKeyAsync(userId, keyId, tokens, ct))
        {
            return LedgerResult.KeyLimitExceeded;
        }

        var subscriptions = await LockSubscriptionsAsync(userId, now, ct);
        // The one that ends first loses its tokens first.
        var taken = subscriptions.OrderBy(s => s.PeriodEnd).Aggregate(0, (sum, s) => sum + s.Take(tokens - sum, now));
        var rest = tokens - taken;
        if (rest > 0 && await db.Wallets.Where(w => w.UserId == userId && w.Balance >= rest)
            .ExecuteUpdateAsync(set => set.SetProperty(w => w.Balance, w => w.Balance - rest), ct) == 0)
        {
            Forget(subscriptions);
            return LedgerResult.InsufficientFunds;
        }

        await FinishAsync(LedgerEntryType.SpeechCharge, jobId, -rest, -taken, subscriptions, ct);
        await transaction.CommitAsync(ct);
        return LedgerResult.Applied;
    }

    /// <summary>
    /// Reserves the tokens of a key in the same transaction as the wallet charge. Rolling the charge back also rolls
    /// this reservation back, so a limit cannot be consumed by a job that was never ordered.
    /// </summary>
    private async Task<bool> TryChargeKeyAsync(Guid userId, Guid keyId, int tokens, CancellationToken ct) =>
        await db.ApiKeys.Where(k => k.Id == keyId && k.UserId == userId
            && (k.TokenLimit == null || k.TokensSpent - k.TokensRefunded + tokens <= k.TokenLimit.Value))
            .ExecuteUpdateAsync(set => set
                .SetProperty(k => k.TokensSpent, k => k.TokensSpent + tokens)
                .SetProperty(k => k.Orders, k => k.Orders + 1), ct) == 1;

    public async Task RefundAsync(Guid userId, Guid jobId, Guid? apiKeyId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        var charge = await db.LedgerEntries.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Type == LedgerEntryType.SpeechCharge && e.ReferenceId == jobId, ct);
        if (charge is null || !await AddEntryAsync(userId, LedgerEntryType.SpeechRefund, jobId, now, ct))
        {
            return;
        }

        if (apiKeyId is { } keyId)
        {
            var chargedTokens = (long)-charge.Amount - charge.SubscriptionAmount;
            await db.ApiKeys.Where(k => k.Id == keyId && k.UserId == userId)
                .ExecuteUpdateAsync(set => set.SetProperty(k => k.TokensRefunded, k => k.TokensRefunded + chargedTokens), ct);
        }

        var subscriptions = await LockSubscriptionsAsync(userId, now, ct);
        var returned = subscriptions.Aggregate(
            0, (sum, s) => sum + s.Return(-charge.SubscriptionAmount - sum, charge.CreatedAt, now));
        await db.Wallets.Where(w => w.UserId == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(w => w.Balance, w => w.Balance - charge.Amount), ct);
        await FinishAsync(LedgerEntryType.SpeechRefund, jobId, -charge.Amount, returned, subscriptions, ct);
        await transaction.CommitAsync(ct);
    }

    /// <returns>False if there is one already. The amounts are written at the end.</returns>
    private async Task<bool> AddEntryAsync(
        Guid userId, LedgerEntryType type, Guid referenceId, DateTimeOffset now, CancellationToken ct) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO billing.ledger ("Id", "UserId", "Type", "ReferenceId", "Amount", "CreatedAt")
            VALUES ({Guid.CreateVersion7()}, {userId}, {type.ToString()}, {referenceId}, 0, {now})
            ON CONFLICT ("Type", "ReferenceId") DO NOTHING
            """, ct) > 0;

    private Task<List<Subscription>> LockSubscriptionsAsync(Guid userId, DateTimeOffset now, CancellationToken ct) =>
        db.Subscriptions.FromSql(
            $"""SELECT * FROM billing.subscriptions WHERE "UserId" = {userId} AND "PeriodEnd" > {now} ORDER BY "Id" FOR UPDATE""")
            .ToListAsync(ct);

    private async Task FinishAsync(
        LedgerEntryType type, Guid referenceId, int amount, int subscriptionAmount, List<Subscription> subscriptions,
        CancellationToken ct)
    {
        await db.LedgerEntries.Where(e => e.Type == type && e.ReferenceId == referenceId)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.Amount, amount)
                .SetProperty(e => e.SubscriptionAmount, subscriptionAmount), ct);
        foreach (var subscription in subscriptions)
        {
            await db.Subscriptions.Where(s => s.Id == subscription.Id).ExecuteUpdateAsync(
                set => set.SetProperty(s => s.TokensLeft, subscription.TokensLeft)
                    .SetProperty(s => s.MonthStart, subscription.MonthStart), ct);
        }

        Forget(subscriptions);
    }

    /// <summary>The next charge must read them again, and other changes of this request must not save them.</summary>
    private void Forget(List<Subscription> subscriptions) =>
        subscriptions.ForEach(s => db.Entry(s).State = EntityState.Detached);

    public async Task<LedgerResult> ApplyAsync(LedgerEntry entry, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var type = entry.Type.ToString();
        var inserted = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO billing.ledger ("Id", "UserId", "Type", "ReferenceId", "Amount", "CreatedAt")
            VALUES ({entry.Id}, {entry.UserId}, {type}, {entry.ReferenceId}, {entry.Amount}, {entry.CreatedAt})
            ON CONFLICT ("Type", "ReferenceId") DO NOTHING
            """, ct);
        if (inserted == 0)
        {
            return LedgerResult.AlreadyApplied;
        }

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO billing.wallets ("UserId", "Balance") VALUES ({entry.UserId}, 0)
            ON CONFLICT ("UserId") DO NOTHING
            """, ct);
        var updated = await db.Wallets
            .Where(w => w.UserId == entry.UserId && w.Balance + entry.Amount >= 0)
            .ExecuteUpdateAsync(set => set.SetProperty(w => w.Balance, w => w.Balance + entry.Amount), ct);
        if (updated == 0)
        {
            return LedgerResult.InsufficientFunds;
        }

        await transaction.CommitAsync(ct);
        return LedgerResult.Applied;
    }

    public async Task<int> TakeBackAsync(
        PaymentOrder order, Guid refundId, int totalTokens, DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // The locks are kept until the end, so a second refund or a new recording waits for its turn.
        var returned = (await db.Database.SqlQuery<int>(
            $"""SELECT "RefundedTokens" AS "Value" FROM billing.orders WHERE "Id" = {order.Id} FOR UPDATE""")
            .ToListAsync(ct)).Single();
        if (totalTokens <= returned)
        {
            return 0;
        }

        var balance = (await db.Database.SqlQuery<int>(
            $"""SELECT "Balance" AS "Value" FROM billing.wallets WHERE "UserId" = {order.UserId} FOR UPDATE""")
            .ToListAsync(ct)).SingleOrDefault();
        var taken = Math.Min(totalTokens - returned, balance);
        var type = nameof(LedgerEntryType.PurchaseRefund);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO billing.ledger ("Id", "UserId", "Type", "ReferenceId", "Amount", "CreatedAt")
            VALUES ({Guid.CreateVersion7()}, {order.UserId}, {type}, {refundId}, {-taken}, {now})
            """, ct);
        await db.Wallets.Where(w => w.UserId == order.UserId)
            .ExecuteUpdateAsync(set => set.SetProperty(w => w.Balance, w => w.Balance - taken), ct);
        await db.PaymentOrders.Where(o => o.Id == order.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.RefundedTokens, totalTokens), ct);

        await transaction.CommitAsync(ct);
        return taken;
    }

    public async Task DeleteAsync(Guid userId, CancellationToken ct)
    {
        await db.LedgerEntries.Where(e => e.UserId == userId).ExecuteDeleteAsync(ct);
        await db.Wallets.Where(w => w.UserId == userId).ExecuteDeleteAsync(ct);
        await db.Subscriptions.Where(s => s.UserId == userId).ExecuteDeleteAsync(ct);
    }
}
