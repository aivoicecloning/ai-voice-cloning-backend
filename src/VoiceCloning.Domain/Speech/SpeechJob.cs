namespace VoiceCloning.Domain.Speech;

public sealed class SpeechJob
{
    private SpeechJob() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }

    /// <summary>The key that ordered the recording. Null for recordings made in the studio.</summary>
    public Guid? ApiKeyId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid TextId { get; private set; }

    /// <summary>Null when it was not asked for together with the recording.</summary>
    public ProjectText? Source { get; private set; }

    /// <summary>Null until the person names the recording. Until then it is called after its text.</summary>
    public string? Name { get; private set; }

    /// <summary>Counts the recordings of the text in this language. The others keep theirs when one is deleted.</summary>
    public int Number { get; private set; }
    public Guid VoiceId { get; private set; }

    /// <summary>Copied from the voice so that history stays readable after the voice is deleted.</summary>
    public string VoiceName { get; private set; } = "";

    /// <summary>What was voiced. The text of the project can be changed later.</summary>
    public string Text { get; private set; } = "";
    public string Language { get; private set; } = "";

    /// <summary>What the voice says instead of a text in another language. Null when the text needs no translation.</summary>
    public string? TranslatedText { get; private set; }

    /// <summary>The user agreed that the voice sample may be processed by third-party services.</summary>
    public bool AllowExternal { get; private set; }

    /// <summary>Repeats the way the text was spoken. Null for recordings made before it was kept.</summary>
    public int? Seed { get; private set; }

    public int Cost { get; private set; }
    public SpeechJobStatus Status { get; private set; }
    public int Attempts { get; private set; }
    public string? AudioKey { get; private set; }
    public string? AudioContentType { get; private set; }
    public bool UsedFallback { get; private set; }
    public string? ErrorCode { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>When the message for the workers was sent; null while it still has to be sent.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    public string SpokenText => TranslatedText ?? Text;
    public bool IsFinished => Status is SpeechJobStatus.Completed or SpeechJobStatus.Failed;

    public static SpeechJob Create(
        Guid userId, ProjectText text, Guid voiceId, string voiceName, string language, int number, bool allowExternal, int cost,
        DateTimeOffset now, Guid? apiKeyId = null, int? seed = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            ApiKeyId = apiKeyId,
            ProjectId = text.ProjectId,
            TextId = text.Id,
            Source = text,
            Number = number,
            VoiceId = voiceId,
            VoiceName = voiceName,
            Text = text.Text,
            Language = language,
            AllowExternal = allowExternal,
            Seed = seed ?? Random.Shared.Next(),
            Cost = cost,
            Status = SpeechJobStatus.Queued,
            CreatedAt = now,
            UpdatedAt = now,
            PublishedAt = now,
        };

    public void Rename(string name) => Name = name;

    /// <summary>The texts were merged.</summary>
    public void MoveTo(ProjectText text, int number)
    {
        TextId = text.Id;
        Source = text;
        Number = number;
    }

    public void Start(DateTimeOffset now)
    {
        Require(SpeechJobStatus.Queued);
        Status = SpeechJobStatus.Running;
        Attempts++;
        UpdatedAt = now;
    }

    public void SetTranslation(string translatedText) => TranslatedText = translatedText;

    public void Complete(string audioKey, string contentType, bool usedFallback, DateTimeOffset now)
    {
        Require(SpeechJobStatus.Running);
        Status = SpeechJobStatus.Completed;
        AudioKey = audioKey;
        AudioContentType = contentType;
        UsedFallback = usedFallback;
        UpdatedAt = now;
    }

    public void ReturnToQueue(DateTimeOffset now)
    {
        Require(SpeechJobStatus.Running);
        Status = SpeechJobStatus.Queued;
        UpdatedAt = now;
        PublishedAt = null;
    }

    public void Fail(string errorCode, DateTimeOffset now)
    {
        Require(SpeechJobStatus.Running);
        Status = SpeechJobStatus.Failed;
        ErrorCode = errorCode;
        UpdatedAt = now;
    }

    private void Require(SpeechJobStatus expected)
    {
        if (Status != expected)
        {
            throw new InvalidOperationException($"Speech job {Id} is {Status}, expected {expected}.");
        }
    }
}
