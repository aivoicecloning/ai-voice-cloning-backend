namespace VoiceCloning.Application.Speech;

public sealed class SpeechOptions
{
    public const string Section = "Speech";

    public int GuestMaxCharacters { get; init; } = 300;
    public int MaxCharacters { get; init; } = 5000;
    public int MaxActiveJobs { get; init; } = 3;
    public int MaxAttempts { get; init; } = 3;

    /// <summary>A queued job untouched for this long is published again; this is also the pause between attempts.</summary>
    public TimeSpan RequeueAfter { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>A running job untouched for this long is considered abandoned by a crashed worker.</summary>
    public TimeSpan AbandonedAfter { get; init; } = TimeSpan.FromMinutes(20);
}
