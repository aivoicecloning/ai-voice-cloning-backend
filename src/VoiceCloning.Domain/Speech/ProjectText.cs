namespace VoiceCloning.Domain.Speech;

/// <summary>A text of a project. It can be voiced many times, and it keeps all its recordings.</summary>
public sealed class ProjectText
{
    private ProjectText() { }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Text { get; private set; } = "";

    /// <summary>Null until the person names the text. Then lists show its first words.</summary>
    public string? Name { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the first recording was ordered. Null while the text only waits.</summary>
    public DateTimeOffset? VoicedAt { get; private set; }

    public static ProjectText Create(Guid projectId, string text, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), ProjectId = projectId, Text = text, CreatedAt = now };

    public void Change(string text) => Text = text;

    public void Rename(string name) => Name = name;

    public void MarkVoiced(DateTimeOffset now) => VoicedAt ??= now;
}
