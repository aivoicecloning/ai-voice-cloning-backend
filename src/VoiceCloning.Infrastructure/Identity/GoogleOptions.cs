namespace VoiceCloning.Infrastructure.Identity;

public sealed class GoogleOptions
{
    public const string Section = "Google";

    public string ClientId { get; init; } = "";
}
