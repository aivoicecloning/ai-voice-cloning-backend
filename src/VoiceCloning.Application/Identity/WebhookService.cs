using System.Text.Json;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public static class WebhookEvents
{
    public const string SpeechCompleted = "speech.completed";
    public const string SpeechFailed = "speech.failed";
    public const string VoiceTrainingCompleted = "voice_training.completed";
    public const string VoiceTrainingFailed = "voice_training.failed";
    public const string VoiceTrainingCancelled = "voice_training.cancelled";
}

public sealed record WebhookEvent(Guid Id, string Type, DateTimeOffset CreatedAt, object Data);

public interface IWebhookDeliveryRepository
{
    void Add(WebhookDelivery delivery);
    Task<IReadOnlyList<Guid>> ListDueIdsAsync(DateTimeOffset now, int limit, CancellationToken ct);
    Task<bool> TryLockAsync(Guid id, DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct);
    Task<WebhookDelivery?> FindAsync(Guid id, CancellationToken ct);
    Task<int> DeleteFinishedBeforeAsync(DateTimeOffset moment, CancellationToken ct);
}

/// <summary>The delivery itself is implemented where HTTP and network safety live.</summary>
public interface IWebhookSender
{
    Task SendAsync(WebhookDelivery delivery, ApiKey key, CancellationToken ct);
}

public interface IWebhookEventWriter
{
    Task NotifyAsync(
        Guid? apiKeyId, Guid userId, string eventType, object data, CancellationToken ct);
}

/// <summary>Writes webhook events together with the state change they describe, in one database transaction.</summary>
internal sealed class WebhookService(
    IApiKeyRepository keys, IWebhookDeliveryRepository deliveries, TimeProvider clock) : IWebhookEventWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task NotifyAsync(
        Guid? apiKeyId, Guid userId, string eventType, object data, CancellationToken ct)
    {
        if (apiKeyId is not { } keyId)
        {
            return;
        }

        var key = await keys.FindByIdAsync(keyId, ct);
        if (key?.WebhookUrl is null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7();
        var payload = JsonSerializer.Serialize(new WebhookEvent(id, eventType, now, data), JsonOptions);
        deliveries.Add(WebhookDelivery.Create(id, key.Id, userId, eventType, payload, now));
    }
}
