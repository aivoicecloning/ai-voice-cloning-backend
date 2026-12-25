using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Infrastructure.Storage;

/// <summary>Keeps files in a bucket under the same keys as <see cref="LocalFileStorage"/> does in its folder.</summary>
internal sealed class S3FileStorage(IOptions<StorageOptions> options) : IFileStorage, IDisposable
{
    private readonly string _bucket = options.Value.S3.Bucket;
    private readonly AmazonS3Client _client = CreateClient(options.Value.S3);

    public Task SaveAsync(string key, Stream content, CancellationToken ct) =>
        SaveAsync(_client, _bucket, key, content, ct);

    public Task<Stream> OpenReadAsync(string key, CancellationToken ct) => OpenReadAsync(_client, _bucket, key, ct);

    public Task DeleteAsync(string key, CancellationToken ct) => _client.DeleteObjectAsync(_bucket, key, ct);

    public void Dispose() => _client.Dispose();

    internal static async Task SaveAsync(
        AmazonS3Client client, string bucket, string key, Stream content, CancellationToken ct) =>
        await client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = content,
            AutoCloseStream = false,
            // Not every storage understands signed chunks.
            UseChunkEncoding = false,
        }, ct);

    internal static async Task<Stream> OpenReadAsync(
        AmazonS3Client client, string bucket, string key, CancellationToken ct)
    {
        try
        {
            using var response = await client.GetObjectAsync(bucket, key, ct);

            // Players ask for ranges, and those need a stream with a position. The files are a few megabytes at most.
            var content = new MemoryStream((int)response.ContentLength);
            await response.ResponseStream.CopyToAsync(content, ct);
            content.Position = 0;
            return content;
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode == "NoSuchKey")
        {
            throw new FileNotFoundException("The file is not in the bucket.", key, exception);
        }
    }

    internal static AmazonS3Client CreateClient(S3Options s3, string? address = null) => new(
        new BasicAWSCredentials(s3.AccessKey, s3.SecretKey),
        new AmazonS3Config
        {
            ServiceURL = address ?? s3.ServiceUrl,
            AuthenticationRegion = s3.Region,
            ForcePathStyle = true,
            // Other storages than Amazon may reject the newer checksums.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });
}
