namespace VoiceCloning.Application.Identity;

public sealed record WebhookEvent(Guid Id, string Type, DateTimeOffset CreatedAt, object Data);
