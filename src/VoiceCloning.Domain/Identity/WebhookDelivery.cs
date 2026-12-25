namespace VoiceCloning.Domain.Identity;

public enum WebhookDeliveryStatus
{
    Queued,
    Delivered,
    Failed,
}

/// <summary>
/// One signed event waiting to be delivered. The exact payload is kept because its bytes are what the signature covers.
/// </summary>
public sealed class WebhookDelivery
{
    private WebhookDelivery() { }

    public Guid Id { get; private set; }
    public Guid ApiKeyId { get; private set; }
    public Guid UserId { get; private set; }
    public string EventType { get; private set; } = "";
    public string Payload { get; private set; } = "";
    public int Attempts { get; private set; }
    public WebhookDeliveryStatus Status { get; private set; }
    public DateTimeOffset NextAttemptAt { get; private set; }

    /// <summary>While a worker is sending it. An expired lock lets another worker repeat the delivery.</summary>
    public DateTimeOffset? LockedUntil { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    public static WebhookDelivery Create(
        Guid id, Guid apiKeyId, Guid userId, string eventType, string payload, DateTimeOffset now) =>
        new()
        {
            Id = id,
            ApiKeyId = apiKeyId,
            UserId = userId,
            EventType = eventType,
            Payload = payload,
            Status = WebhookDeliveryStatus.Queued,
            NextAttemptAt = now,
            CreatedAt = now,
        };

    public void MarkDelivered(DateTimeOffset now)
    {
        RequireQueued();
        Attempts++;
        Status = WebhookDeliveryStatus.Delivered;
        LockedUntil = null;
        FinishedAt = now;
    }

    public void MarkFailedAttempt(DateTimeOffset now, TimeSpan retryAfter, bool isFinal)
    {
        RequireQueued();
        Attempts++;
        if (isFinal)
        {
            Status = WebhookDeliveryStatus.Failed;
            FinishedAt = now;
        }
        else
        {
            NextAttemptAt = now + retryAfter;
        }

        LockedUntil = null;
    }

    private void RequireQueued()
    {
        if (Status != WebhookDeliveryStatus.Queued)
        {
            throw new InvalidOperationException($"Webhook delivery {Id} is already {Status}.");
        }
    }
}
