using System.Text.Json;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IWebhookDeliveryRepository
{
    void Add(WebhookDelivery delivery);
    Task<IReadOnlyList<Guid>> ListDueIdsAsync(DateTimeOffset now, int limit, CancellationToken ct);
    Task<bool> TryLockAsync(Guid id, DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct);
    Task<WebhookDelivery?> FindAsync(Guid id, CancellationToken ct);
    Task<int> DeleteFinishedBeforeAsync(DateTimeOffset moment, CancellationToken ct);
}
