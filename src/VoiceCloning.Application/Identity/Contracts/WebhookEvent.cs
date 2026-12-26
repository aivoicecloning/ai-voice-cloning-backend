using System.Text.Json;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public sealed record WebhookEvent(Guid Id, string Type, DateTimeOffset CreatedAt, object Data);
