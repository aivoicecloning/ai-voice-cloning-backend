using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IRecordingManagement
{
    Task<SpeechJob> RenameAsync(Guid jobId, Guid userId, string name, CancellationToken ct);
    Task DeleteAsync(Guid jobId, Guid userId, CancellationToken ct);
}

internal interface IProjectRecordings
{
    Task DeleteProjectAsync(Guid projectId, CancellationToken ct);
    Task DeleteTextAsync(Guid textId, CancellationToken ct);
    Task MoveAsync(IReadOnlyCollection<Guid> textIds, ProjectText target, CancellationToken ct);
}

public interface IRecordingCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}

internal sealed class RecordingManagement(
    IRecordingMaintenanceRepository jobs, IRecordingQueries recordings, IFileStorage files, IUnitOfWork unitOfWork, TimeProvider clock)
    : IRecordingManagement, IProjectRecordings, IRecordingCleanup
{
    /// <summary>Has room for the title of a text with the language and the number after it.</summary>
    private const int MaxNameLength = 100;

    /// <summary>From now on the recording is not called after its text any more.</summary>
    public async Task<SpeechJob> RenameAsync(Guid jobId, Guid userId, string name, CancellationToken ct)
    {
        var job = await recordings.GetAsync(jobId, userId, ct);
        RequireFinished(job);
        job.Rename(ItemName.Validate(name, MaxNameLength));
        await unitOfWork.SaveChangesAsync(ct);
        return job;
    }

    public async Task DeleteAsync(Guid jobId, Guid userId, CancellationToken ct)
    {
        var job = await recordings.GetAsync(jobId, userId, ct);
        RequireFinished(job);
        await DeleteAsync(job, ct);
    }

    /// <summary>Deletes all recordings of a project, or none if one of them is still being made.</summary>
    public async Task DeleteProjectAsync(Guid projectId, CancellationToken ct) =>
        await DeleteFinishedAsync(await jobs.ListByProjectAsync(projectId, ct), ct);

    /// <summary>Deletes all recordings of a text, or none if one of them is still being made.</summary>
    public async Task DeleteTextAsync(Guid textId, CancellationToken ct) =>
        await DeleteFinishedAsync(await jobs.ListByTextsAsync([textId], ct), ct);

    /// <summary>
    /// Gives the recordings of the texts to one of them, where they are numbered after its own ones. Saved by the caller.
    /// A recording that is being made must not be touched: its worker would not be able to save the result.
    /// </summary>
    public async Task MoveAsync(IReadOnlyCollection<Guid> textIds, ProjectText target, CancellationToken ct)
    {
        var moved = await jobs.ListByTextsAsync(textIds, ct);
        RequireFinished(moved);
        foreach (var sameLanguage in moved.GroupBy(job => job.Language))
        {
            var number = sameLanguage.Where(job => job.TextId == target.Id).Max(job => (int?)job.Number) ?? 0;
            foreach (var job in sameLanguage.Where(job => job.TextId != target.Id).OrderBy(job => job.CreatedAt))
            {
                job.MoveTo(target, ++number);
            }
        }

        if (moved.Count > 0)
        {
            target.MarkVoiced(clock.GetUtcNow());
        }
    }

    public async Task DeleteAllAsync(Guid userId, CancellationToken ct)
    {
        foreach (var job in await jobs.ListAllAsync(userId, ct))
        {
            await DeleteAsync(job, ct);
        }
    }

    private async Task DeleteFinishedAsync(IReadOnlyList<SpeechJob> owned, CancellationToken ct)
    {
        RequireFinished(owned);
        foreach (var job in owned)
        {
            await DeleteAsync(job, ct);
        }
    }

    private static void RequireFinished(IReadOnlyList<SpeechJob> owned)
    {
        foreach (var job in owned)
        {
            RequireFinished(job);
        }
    }

    private static void RequireFinished(SpeechJob job)
    {
        if (!job.IsFinished)
        {
            throw new AppException(ErrorKind.Conflict, "job_in_progress", "Wait until the recording is ready.");
        }
    }

    private async Task DeleteAsync(SpeechJob job, CancellationToken ct)
    {
        if (job.AudioKey is { } key)
        {
            await files.DeleteAsync(key, ct);
        }

        jobs.Remove(job);
        await unitOfWork.SaveChangesAsync(ct);
    }
}
