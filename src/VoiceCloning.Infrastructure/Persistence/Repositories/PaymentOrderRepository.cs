using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class PaymentOrderRepository(AppDbContext db) : IPaymentOrderRepository
{
    public Task<PaymentOrder?> FindAsync(Guid id, CancellationToken ct) =>
        db.PaymentOrders.FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<IReadOnlyList<string>> ListPurchasedPackagesAsync(Guid userId, CancellationToken ct) =>
        await db.PaymentOrders
            .Where(o => o.UserId == userId && o.Status == PaymentOrderStatus.Paid && o.Months == 0 && o.RefundedTokens < o.Tokens)
            .Select(o => o.PackageId)
            .Distinct()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PaymentOrder>> ListPaidSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct) =>
        await db.PaymentOrders.AsNoTracking()
            .Where(o => o.UserId == userId && o.Status == PaymentOrderStatus.Paid && o.PaidAt > since)
            .OrderByDescending(o => o.PaidAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PaymentOrder>> ListUnconfirmedAsync(int count, CancellationToken ct) =>
        await db.PaymentOrders
            .Where(o => o.Status == PaymentOrderStatus.Paid && o.ConfirmedAt == null && o.Email != null)
            // The newest first: letters that can never be sent do not block the line.
            .OrderByDescending(o => o.PaidAt)
            .Take(count)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PaymentOrder>> ListUnconfirmedWithdrawalsAsync(int count, CancellationToken ct) =>
        await db.PaymentOrders
            .Where(o => o.WithdrawnAt != null && o.WithdrawalConfirmedAt == null)
            .OrderByDescending(o => o.WithdrawnAt)
            .Take(count)
            .ToListAsync(ct);

    public void Add(PaymentOrder order) => db.PaymentOrders.Add(order);
}
