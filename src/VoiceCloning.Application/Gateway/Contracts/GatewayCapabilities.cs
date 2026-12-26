namespace VoiceCloning.Application.Gateway;

/// <param name="Languages">What voices speak.</param>
/// <param name="Translations">What a text can be translated into.</param>
public sealed record GatewayCapabilities(IReadOnlyList<string> Languages, IReadOnlyList<string> Translations);
