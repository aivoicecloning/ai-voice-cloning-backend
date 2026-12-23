namespace VoiceCloning.Application.Speech;

public sealed class SpeechOptions
{
    public const string Section = "Speech";

    public int MaxCharacters { get; init; } = 5000;
    public int MaxActiveJobs { get; init; } = 3;
    /// <summary>How many texts of a project can be voiced by one request. All of them join the queue at once.</summary>
    public int MaxTextsAtOnce { get; init; } = 100;

    public int MaxProjectsPerUser { get; init; } = 100;
    public int MaxAttempts { get; init; } = 3;

    /// <summary>A queued job untouched for this long is published again; this is also the pause between attempts.</summary>
    public TimeSpan RequeueAfter { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>A running job untouched for this long is considered abandoned by a crashed worker.</summary>
    public TimeSpan AbandonedAfter { get; init; } = TimeSpan.FromMinutes(20);
}
