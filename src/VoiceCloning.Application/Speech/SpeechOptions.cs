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

    /// <summary>
    /// The pause between attempts, and how long a message may be on its way before an empty queue means that it is lost.
    /// </summary>
    public TimeSpan RequeueAfter { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>A job waiting for this long is published again even when the queue is not empty.</summary>
    public TimeSpan RepublishAfter { get; init; } = TimeSpan.FromHours(1);

    /// <summary>A running job untouched for this long is considered abandoned by a crashed worker.</summary>
    public TimeSpan AbandonedAfter { get; init; } = TimeSpan.FromMinutes(20);
}
