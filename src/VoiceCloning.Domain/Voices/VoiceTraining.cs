namespace VoiceCloning.Domain.Voices;

public enum VoiceTrainingStatus
{
    Queued,
    Running,
    Completed,
    Failed,
    Cancelled,
}

/// <summary>Teaches the model one voice from a long recording. It takes minutes and a rented GPU.</summary>
public sealed class VoiceTraining
{
    private VoiceTraining() { }

    public Guid Id { get; private set; }
    public Guid VoiceId { get; private set; }
    public Guid UserId { get; private set; }

    /// <summary>The key that ordered the training. Null for trainings started in the studio.</summary>
    public Guid? ApiKeyId { get; private set; }
    public string Language { get; private set; } = "";
    public VoiceTrainingStatus Status { get; private set; }

    /// <summary>The job at the training service. Null until it has accepted the order.</summary>
    public string? ExternalId { get; private set; }

    public string? ErrorCode { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsFinished => Status is not (VoiceTrainingStatus.Queued or VoiceTrainingStatus.Running);

    /// <summary>Everything of one training lies together, so nothing is forgotten when it is deleted.</summary>
    public string RecordingKey => $"trainings/{UserId}/{Id}/recording";
    public string ResultKey => $"trainings/{UserId}/{Id}/result.json";
    public string AdapterKey => $"trainings/{UserId}/{Id}/voice.safetensors";

    public static VoiceTraining Create(Voice voice, Guid userId, DateTimeOffset now, Guid? apiKeyId = null) => new()
    {
        Id = Guid.CreateVersion7(),
        VoiceId = voice.Id,
        UserId = userId,
        ApiKeyId = apiKeyId,
        Language = voice.Language,
        Status = VoiceTrainingStatus.Queued,
        CreatedAt = now,
        UpdatedAt = now,
    };

    /// <summary>Saved before the order is sent: of two workers only one can do this, so a GPU is never rented twice.</summary>
    public void Start(DateTimeOffset now) => Change(VoiceTrainingStatus.Queued, VoiceTrainingStatus.Running, now);

    public void Accept(string externalId) => ExternalId = externalId;

    public void ReturnToQueue(DateTimeOffset now) =>
        Change(VoiceTrainingStatus.Running, VoiceTrainingStatus.Queued, now);

    public void Complete(DateTimeOffset now) =>
        Change(VoiceTrainingStatus.Running, VoiceTrainingStatus.Completed, now);

    public void Fail(string errorCode, DateTimeOffset now)
    {
        Change(Status, VoiceTrainingStatus.Failed, now);
        ErrorCode = errorCode;
    }

    public void Cancel(DateTimeOffset now) => Change(Status, VoiceTrainingStatus.Cancelled, now);

    private void Change(VoiceTrainingStatus from, VoiceTrainingStatus to, DateTimeOffset now)
    {
        if (IsFinished || Status != from)
        {
            throw new InvalidOperationException($"Training {Id} is {Status} and cannot become {to}.");
        }

        Status = to;
        UpdatedAt = now;
    }
}
