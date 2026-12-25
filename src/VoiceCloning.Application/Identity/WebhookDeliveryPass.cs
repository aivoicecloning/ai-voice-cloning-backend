using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IWebhookDeliveryPass
{
    Task RunAsync(CancellationToken ct);
}

/// <summary>
/// Sends queued webhooks. Delivery is at-least-once; the event ID lets receivers ignore a repeated one.
/// </summary>
internal sealed class WebhookDeliveryPass(
    IWebhookDeliveryRepository deliveries, IApiKeyRepository keys, IWebhookSender sender, IUnitOfWork unitOfWork,
    TimeProvider clock, ILogger<WebhookDeliveryPass> logger) : IWebhookDeliveryPass
{
    private const int BatchSize = 20;
    private const int MaxAttempts = 10;
    private static readonly TimeSpan LockTime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        foreach (var id in await deliveries.ListDueIdsAsync(now, BatchSize, ct))
        {
            if (!await deliveries.TryLockAsync(id, now, now + LockTime, ct))
            {
                continue;
            }

            await DeliverAsync(id, ct);
        }

        var removed = await deliveries.DeleteFinishedBeforeAsync(now - Retention, ct);
        if (removed > 0)
        {
            logger.LogInformation("Deleted {Count} finished webhook deliveries", removed);
        }
    }

    private async Task DeliverAsync(Guid id, CancellationToken ct)
    {
        var delivery = await deliveries.FindAsync(id, ct);
        if (delivery is null)
        {
            return;
        }

        var key = await keys.FindByIdAsync(delivery.ApiKeyId, ct);
        if (key?.WebhookUrl is null)
        {
            delivery.MarkFailedAttempt(clock.GetUtcNow(), TimeSpan.Zero, isFinal: true);
            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        try
        {
            await sender.SendAsync(delivery, key, ct);
            delivery.MarkDelivered(clock.GetUtcNow());
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            var attempts = delivery.Attempts + 1;
            delivery.MarkFailedAttempt(clock.GetUtcNow(), RetryDelay(attempts), attempts >= MaxAttempts);
            logger.LogWarning(
                exception, "Webhook delivery {DeliveryId} attempt {Attempt} failed", delivery.Id, attempts);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    private static TimeSpan RetryDelay(int attempts) =>
        TimeSpan.FromSeconds(Math.Min(3600, 30 * Math.Pow(2, attempts - 1)));
}
