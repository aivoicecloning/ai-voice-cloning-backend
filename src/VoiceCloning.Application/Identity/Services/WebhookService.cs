using System.Text.Json;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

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
