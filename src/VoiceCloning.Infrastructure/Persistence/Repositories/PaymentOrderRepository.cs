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

    public void Add(PaymentOrder order) => db.PaymentOrders.Add(order);
}
