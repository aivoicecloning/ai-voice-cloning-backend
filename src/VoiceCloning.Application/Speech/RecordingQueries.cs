using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IRecordingQueries
{
    Task<Page<SpeechJob>> ListAsync(
        Guid userId, Guid? projectId, Guid? textId, string? search, int skip, int take, CancellationToken ct);
    Task<Page<SpeechJob>> ListAsync(Guid userId, IReadOnlyList<Guid> ids, CancellationToken ct);
    Task<SpeechJob> GetAsync(Guid jobId, Guid userId, CancellationToken ct);
    Task<(Stream Content, string ContentType)> OpenAudioAsync(
        Guid jobId, Guid userId, CancellationToken ct);
}

internal sealed class RecordingQueries(
    ISpeechJobRepository jobs, IFileStorage files, ICurrentApiKey apiKeys) : IRecordingQueries
{
    private const int MaxPageSize = 50;

    /// <param name="projectId">Null means the default project, unless a text is given.</param>
    public Task<Page<SpeechJob>> ListAsync(
        Guid userId, Guid? projectId, Guid? textId, string? search, int skip, int take, CancellationToken ct) =>
        jobs.ListAsync(
            userId, projectId, textId, search?.Trim(), Math.Max(skip, 0), Math.Clamp(take, 1, MaxPageSize), ct);

    /// <summary>For following recordings that are being made. At most a page of them is returned.</summary>
    public async Task<Page<SpeechJob>> ListAsync(Guid userId, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var found = await jobs.ListAsync(userId, [.. ids.Take(MaxPageSize)], ct);
        return new Page<SpeechJob>(found, found.Count);
    }

    public async Task<SpeechJob> GetAsync(Guid jobId, Guid userId, CancellationToken ct)
    {
        var job = await jobs.FindAsync(jobId, ct);
        return job is not null && job.UserId == userId && apiKeys.CanRead(job.ApiKeyId)
            ? job
            : throw AppException.NotFound("Recording");
    }

    public async Task<(Stream Content, string ContentType)> OpenAudioAsync(
        Guid jobId, Guid userId, CancellationToken ct)
    {
        var job = await GetAsync(jobId, userId, ct);
        return job is { AudioKey: { } key, AudioContentType: { } contentType }
            ? (await files.OpenReadAsync(key, ct), contentType)
            : throw AppException.NotFound("Recording");
    }
}
