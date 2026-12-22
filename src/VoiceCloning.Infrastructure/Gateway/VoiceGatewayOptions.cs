namespace VoiceCloning.Infrastructure.Gateway;

public sealed class VoiceGatewayOptions
{
    public const string Section = "VoiceGateway";

    /// <summary>When empty, the built-in stub answers, so the project runs without any speech engine.</summary>
    public Uri? BaseUrl { get; init; }

    public string ApiKey { get; init; } = "";

    /// <summary>Must stay below the time after which a running job is considered abandoned.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(15);
}
