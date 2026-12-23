namespace VoiceCloning.Domain.Speech;

/// <summary>A text that waits in a project until the user decides to voice it.</summary>
public sealed class ProjectText
{
    private ProjectText() { }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Text { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }

    public static ProjectText Create(Guid projectId, string text, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), ProjectId = projectId, Text = text, CreatedAt = now };

    public void Change(string text) => Text = text;
}
