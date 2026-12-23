namespace VoiceCloning.Domain.Speech;

/// <summary>A folder for texts and recordings. Everybody has a default one, which cannot be renamed or deleted.</summary>
public sealed class Project
{
    public const string DefaultName = "Default";

    private Project() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = "";
    public bool IsDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Project Create(Guid userId, string name, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), UserId = userId, Name = name, CreatedAt = now };

    public void Rename(string name) => Name = name;
}
