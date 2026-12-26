namespace VoiceCloning.Application.Identity;

public interface IWebhookEventWriter
{
    Task NotifyAsync(
        Guid? apiKeyId, Guid userId, string eventType, object data, CancellationToken ct);
}
