using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class WebhookDeliveryRepository(AppDbContext db) : IWebhookDeliveryRepository
{
    public void Add(WebhookDelivery delivery) => db.WebhookDeliveries.Add(delivery);

    public async Task<IReadOnlyList<Guid>> ListDueIdsAsync(DateTimeOffset now, int limit, CancellationToken ct) =>
        await db.WebhookDeliveries.AsNoTracking()
            .Where(d => d.Status == WebhookDeliveryStatus.Queued && d.NextAttemptAt <= now
                && (d.LockedUntil == null || d.LockedUntil < now))
            .OrderBy(d => d.NextAttemptAt)
            .Take(limit)
            .Select(d => d.Id)
            .ToListAsync(ct);

    public async Task<bool> TryLockAsync(Guid id, DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct) =>
        await db.WebhookDeliveries
            .Where(d => d.Id == id && d.Status == WebhookDeliveryStatus.Queued && d.NextAttemptAt <= now
                && (d.LockedUntil == null || d.LockedUntil < now))
            .ExecuteUpdateAsync(set => set.SetProperty(d => d.LockedUntil, lockedUntil), ct) == 1;

    public Task<WebhookDelivery?> FindAsync(Guid id, CancellationToken ct) =>
        db.WebhookDeliveries.SingleOrDefaultAsync(d => d.Id == id, ct);

    public async Task<int> DeleteFinishedBeforeAsync(DateTimeOffset moment, CancellationToken ct) =>
        await db.WebhookDeliveries
            .Where(d => d.Status != WebhookDeliveryStatus.Queued && d.FinishedAt < moment)
            .ExecuteDeleteAsync(ct);
}
