using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class PaymentOrderRepository(AppDbContext db) : IPaymentOrderRepository
{
    public Task<PaymentOrder?> FindAsync(Guid id, CancellationToken ct) =>
        db.PaymentOrders.FirstOrDefaultAsync(o => o.Id == id, ct);

    public void Add(PaymentOrder order) => db.PaymentOrders.Add(order);
}
