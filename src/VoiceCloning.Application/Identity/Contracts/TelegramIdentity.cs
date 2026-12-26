using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public sealed record TelegramIdentity(long Id, string? Name);
