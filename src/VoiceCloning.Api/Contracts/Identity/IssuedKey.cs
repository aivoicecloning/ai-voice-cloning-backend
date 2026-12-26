namespace VoiceCloning.Api.Contracts;

public sealed record IssuedKey(KeyInfo Key, string Secret, string? WebhookSecret);
