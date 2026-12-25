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

/// <summary>Any storage with the S3 protocol. Needed when the API and the worker run on different servers.</summary>
public sealed class S3Options
{
    /// <summary>When empty, files are kept in the folder.</summary>
    public string Bucket { get; init; } = "";

    public string ServiceUrl { get; init; } = "";
    /// <summary>The same bucket seen from the internet, for links. When empty, <see cref="ServiceUrl"/>.</summary>
    public string PublicUrl { get; init; } = "";
    public string Region { get; init; } = "auto";
    public string AccessKey { get; init; } = "";
    public string SecretKey { get; init; } = "";
}
