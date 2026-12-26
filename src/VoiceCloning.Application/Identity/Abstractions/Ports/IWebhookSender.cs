using System.Text.Json;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

/// <summary>The delivery itself is implemented where HTTP and network safety live.</summary>
public interface IWebhookSender
{
    Task SendAsync(WebhookDelivery delivery, ApiKey key, CancellationToken ct);
}
