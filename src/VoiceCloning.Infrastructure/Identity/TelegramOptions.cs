namespace VoiceCloning.Infrastructure.Identity;

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    public string ClientId { get; init; } = "";
}
