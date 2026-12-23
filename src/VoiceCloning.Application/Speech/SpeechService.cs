using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <param name="Language">Language to speak in; null keeps the language of the voice and skips translation.</param>
/// <param name="ProjectId">Null means the default project.</param>
public sealed record CreateSpeechCommand(
    Guid VoiceId, string Text, string? Language, bool AllowExternal, Guid? ProjectId);

public sealed class SpeechService(
    ISpeechJobRepository jobs, IProjectRepository projects, VoiceService voices, WalletService wallet, LanguageCatalog languages,
    ISpeechQueue queue, IFileStorage files, IUnitOfWork unitOfWork, IOptions<SpeechOptions> options, TimeProvider clock,
    ILogger<SpeechService> logger)
{
    private const int MaxPageSize = 50;

    public int MaxCharacters => options.Value.MaxCharacters;

    public async Task<SpeechJob> CreateAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct)
    {
        await RequireFreeSlotAsync(userId, ct);
        return await OrderAsync(userId, command, ct);
    }

    public async Task RequireFreeSlotAsync(Guid userId, CancellationToken ct)
    {
        if (await jobs.CountActiveAsync(userId, ct) >= options.Value.MaxActiveJobs)
        {
            throw new AppException(ErrorKind.Conflict, "too_many_active_jobs", "Wait for the current recordings.");
        }
    }

    /// <summary>Orders a recording without looking at how many are already being made.</summary>
    public async Task<SpeechJob> OrderAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct)
    {
        var text = ValidateText(command.Text);
        await ValidateLanguageAsync(command.Language, ct);
        var project = command.ProjectId is { } projectId
            ? await projects.FindAsync(projectId, userId, ct) ?? throw AppException.NotFound("Project")
            : await projects.GetDefaultAsync(userId, clock.GetUtcNow(), ct);

        var voice = await voices.GetAvailableAsync(command.VoiceId, userId, ct);
        var job = SpeechJob.Create(
            userId, project.Id, voice.Id, voice.Name, text, command.Language ?? voice.Language,
            translate: command.Language is not null, command.AllowExternal, cost: text.Length, clock.GetUtcNow());

        if (!await wallet.TryChargeAsync(userId, job.Id, job.Cost, ct))
        {
            throw new AppException(ErrorKind.PaymentRequired, "insufficient_tokens", "Not enough tokens.");
        }

        await SaveOrRefundAsync(job, ct);
        await PublishAsync(job.Id, ct);
        return job;
    }

    /// <summary>Returns the text as it will be voiced.</summary>
    public string ValidateText(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            throw AppException.Validation("text_empty", "Enter some text.");
        }

        return trimmed.Length <= MaxCharacters
            ? trimmed
            : throw AppException.Validation(
                "text_too_long", $"The text must have at most {MaxCharacters} characters.");
    }

    /// <param name="projectId">Null means the default project.</param>
    public Task<Page<SpeechJob>> ListAsync(
        Guid userId, Guid? projectId, int skip, int take, CancellationToken ct) =>
        jobs.ListAsync(userId, projectId, Math.Max(skip, 0), Math.Clamp(take, 1, MaxPageSize), ct);

    public async Task<SpeechJob> GetAsync(Guid jobId, Guid userId, CancellationToken ct)
    {
        var job = await jobs.FindAsync(jobId, ct);
        return job is not null && job.UserId == userId ? job : throw AppException.NotFound("Recording");
    }

    public async Task<(Stream Content, string ContentType)> OpenAudioAsync(
        Guid jobId, Guid userId, CancellationToken ct)
    {
        var job = await GetAsync(jobId, userId, ct);
        return job is { AudioKey: { } key, AudioContentType: { } contentType }
            ? (await files.OpenReadAsync(key, ct), contentType)
            : throw AppException.NotFound("Recording");
    }

    public async Task DeleteAsync(Guid jobId, Guid userId, CancellationToken ct)
    {
        var job = await GetAsync(jobId, userId, ct);
        RequireFinished(job);
        await DeleteAsync(job, ct);
    }

    /// <summary>Deletes all recordings of a project, or none if one of them is still being made.</summary>
    public async Task DeleteProjectAsync(Guid projectId, Guid userId, CancellationToken ct)
    {
        var owned = (await jobs.ListByProjectAsync(projectId, ct)).Where(job => job.UserId == userId).ToList();
        owned.ForEach(RequireFinished);
        foreach (var job in owned)
        {
            await DeleteAsync(job, ct);
        }
    }

    public async Task DeleteAllAsync(Guid userId, CancellationToken ct)
    {
        foreach (var job in await jobs.ListAllAsync(userId, ct))
        {
            await DeleteAsync(job, ct);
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

    private async Task ValidateLanguageAsync(string? language, CancellationToken ct)
    {
        if (language is not null && !(await languages.GetAsync(ct)).Contains(language))
        {
            throw AppException.Validation("language_unsupported", "This language is not supported.");
        }
    }

    private async Task SaveOrRefundAsync(SpeechJob job, CancellationToken ct)
    {
        try
        {
            jobs.Add(job);
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch
        {
            await wallet.RefundAsync(job.UserId, job.Id, job.Cost, CancellationToken.None);
            throw;
        }
    }

    private async Task PublishAsync(Guid jobId, CancellationToken ct)
    {
        try
        {
            await queue.EnqueueAsync(jobId, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The job is already saved, so the recovery pass will publish it once the broker is back.
            logger.LogWarning(exception, "Could not publish speech job {JobId}", jobId);
        }
    }
}
