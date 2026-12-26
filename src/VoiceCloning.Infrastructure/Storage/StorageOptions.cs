namespace VoiceCloning.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>A folder shared by the API and the worker. Not used when a bucket is set.</summary>
    public string Root { get; init; } = "data/files";

    public S3Options S3 { get; init; } = new();

    /// <summary>The bucket for the training of voices. When empty, voices cannot be trained.</summary>
    public S3Options Training { get; init; } = new();
}
