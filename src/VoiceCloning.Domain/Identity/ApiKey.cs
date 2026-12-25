namespace VoiceCloning.Domain.Identity;

public sealed class ApiKey
{
    private ApiKey() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = "";
    public string Prefix { get; private set; } = "";
    public string Digest { get; private set; } = "";
    public bool CanCreate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static ApiKey Create(
        Guid userId, string name, string prefix, string digest, bool canCreate, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(), UserId = userId, Name = name, Prefix = prefix,
            Digest = digest, CanCreate = canCreate, CreatedAt = now,
        };
}
