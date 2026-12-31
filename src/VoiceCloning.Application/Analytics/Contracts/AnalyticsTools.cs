namespace VoiceCloning.Application.Analytics;

/// <summary>Counted by the server and not by the browser.</summary>
public static class AnalyticsTools
{
    public const string VoiceCreated = "voice_created";
    public const string SpeechCreated = "speech_created";

    public static readonly string[] Names = [VoiceCreated, SpeechCreated];
}
