using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Infrastructure.Storage;

/// <summary>
/// Long recordings and trained voices. They always lie in a bucket, because a rented GPU takes and leaves them through
/// links that expire. The other files may stay on the disk.
/// </summary>
internal sealed class TrainingFiles : ITrainingFiles, IDisposable
{
    private readonly TimeProvider _clock;
    private readonly string _bucket;
    private readonly AmazonS3Client? _client;
    private readonly AmazonS3Client? _signer;

    public TrainingFiles(IOptions<StorageOptions> options, TimeProvider clock)
    {
        _clock = clock;
        var training = options.Value.Training;
        _bucket = training.Bucket;
        if (_bucket.Length > 0)
        {
            _client = S3FileStorage.CreateClient(training);
            // A signature is valid only for the address it was made for, and outside the bucket has another one.
            _signer = S3FileStorage.CreateClient(
                training, training.PublicUrl.Length > 0 ? training.PublicUrl : training.ServiceUrl);
        }
    }

    public bool IsEnabled => _client is not null;

    private AmazonS3Client Client => _client ?? throw new InvalidOperationException("Storage:Training is not set.");

    public Task SaveAsync(string key, Stream content, CancellationToken ct) =>
        S3FileStorage.SaveAsync(Client, _bucket, key, content, ct);

    public Task<Stream> OpenReadAsync(string key, CancellationToken ct) =>
        S3FileStorage.OpenReadAsync(Client, _bucket, key, ct);

    public Task DeleteAsync(string key, CancellationToken ct) =>
        IsEnabled ? Client.DeleteObjectAsync(_bucket, key, ct) : Task.CompletedTask;

    public Uri GetReadLink(string key, TimeSpan lifetime) => Sign(key, lifetime, HttpVerb.GET);

    public Uri GetWriteLink(string key, TimeSpan lifetime) => Sign(key, lifetime, HttpVerb.PUT);

    public void Dispose()
    {
        _client?.Dispose();
        _signer?.Dispose();
    }

    private Uri Sign(string key, TimeSpan lifetime, HttpVerb verb)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _bucket, Key = key, Verb = verb, Expires = _clock.GetUtcNow().UtcDateTime + lifetime,
            Protocol = _signer!.Config.ServiceURL.StartsWith("https", StringComparison.Ordinal)
                ? Protocol.HTTPS
                : Protocol.HTTP,
        };
        if (verb is HttpVerb.GET)
        {
            // Cloudflare would keep a copy that opens after the link has expired and the file is deleted.
            request.ResponseHeaderOverrides.CacheControl = "private, no-store";
        }

        return new Uri(_signer.GetPreSignedURL(request));
    }
}
