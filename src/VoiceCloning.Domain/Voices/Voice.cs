namespace VoiceCloning.Domain.Voices;

public sealed class Voice
{
    private Voice() { }

    public Guid Id { get; private set; }

    /// <summary>Null for the built-in voices that every user can see.</summary>
    public Guid? OwnerId { get; private set; }

    public string Name { get; private set; } = "";
    public string Language { get; private set; } = "";
    public string SampleKey { get; private set; } = "";
    public string? Transcript { get; private set; }
    public DateTimeOffset? ConsentConfirmedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The trained voice. Null when only the sample is used.</summary>
    public string? AdapterKey { get; private set; }

    public bool IsPreset => OwnerId is null;

    public bool IsAvailableTo(Guid userId) => IsPreset || OwnerId == userId;

    public void UseAdapter(string key) => AdapterKey = key;

    public void TransferTo(Guid ownerId) => OwnerId = ownerId;

    public static Voice CreateOwned(
        Guid id, Guid ownerId, string name, string language, string sampleKey, string? transcript, DateTimeOffset now) =>
        new()
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            Language = language,
            SampleKey = sampleKey,
            Transcript = transcript,
            ConsentConfirmedAt = now,
            CreatedAt = now,
        };

    public static Voice CreatePreset(
        Guid id, string name, string language, string sampleKey, string? transcript, DateTimeOffset now) =>
        new()
        {
            Id = id,
            Name = name,
            Language = language,
            SampleKey = sampleKey,
            Transcript = transcript,
            CreatedAt = now,
        };
}
