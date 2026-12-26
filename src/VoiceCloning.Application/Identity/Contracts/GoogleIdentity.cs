using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public sealed record GoogleIdentity(string Subject, string Email, string? Name);
