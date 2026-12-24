using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class SubscriptionRepository(AppDbContext db, TimeProvider clock) : ISubscriptionRepository
{
    public async Task<IReadOnlyList<Subscription>> GetActiveAsync(Guid userId, DateTimeOffset now, CancellationToken ct) =>
        await db.Subscriptions.AsNoTracking().Where(s => s.UserId == userId && s.PeriodEnd > now).ToListAsync(ct);

    public async Task<IReadOnlyList<Subscription>> GetNotCanceledAsync(Guid userId, CancellationToken ct) =>
        await db.Subscriptions.AsNoTracking().Where(s => s.UserId == userId && s.CanceledAt == null).ToListAsync(ct);

    public async Task PayAsync(Subscription subscription, SubscriptionPayment payment, CancellationToken ct)
    {
        // Two notifications at once: one of them creates the row, the other waits for it and finds nothing to change.
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO billing.subscriptions ("Id", "UserId", "PackageId", "MonthlyTokens", "PaymentId", "PeriodStart",
                "PeriodEnd", "PeriodMonths", "MonthStart", "TokensLeft")
            VALUES ({subscription.Id}, {subscription.UserId}, {subscription.PackageId}, {subscription.MonthlyTokens},
                {subscription.PaymentId}, {subscription.PeriodStart}, {subscription.PeriodEnd}, {subscription.PeriodMonths},
                {subscription.MonthStart}, {subscription.TokensLeft})
            ON CONFLICT ("Id") DO NOTHING
            """, ct);
        await ChangeAsync(subscription.Id, (s, _) => s.Pay(payment), ct);
    }

    public async Task ChangeAsync(Guid id, Action<Subscription, DateTimeOffset> change, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var subscription = await db.Subscriptions
            .FromSql($"""SELECT * FROM billing.subscriptions WHERE "Id" = {id} FOR UPDATE""").SingleOrDefaultAsync(ct);
        if (subscription is null)
        {
            return;
        }

        change(subscription, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        db.Entry(subscription).State = EntityState.Detached;
    }
}
