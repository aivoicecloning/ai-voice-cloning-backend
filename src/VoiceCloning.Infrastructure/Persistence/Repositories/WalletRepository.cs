using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class WalletRepository(AppDbContext db) : IWalletRepository
{
    public Task<int> GetBalanceAsync(Guid userId, CancellationToken ct) =>
        db.Wallets.Where(w => w.UserId == userId).Select(w => w.Balance).FirstOrDefaultAsync(ct);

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
    }
}
