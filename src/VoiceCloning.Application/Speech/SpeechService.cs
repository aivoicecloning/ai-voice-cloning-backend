using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <param name="Language">Language to speak in; null means the language of the voice.</param>
/// <param name="ProjectId">Null means the default project.</param>
/// <param name="TextId">
/// The text of the project to voice, which gets the new words. Null means the text with the same words, or a new one.
/// </param>
public sealed record CreateSpeechCommand(
    Guid VoiceId, string Text, string? Language, bool AllowExternal, Guid? ProjectId, Guid? TextId = null);

public sealed class SpeechService(
    ISpeechJobRepository jobs, IProjectRepository projects, IVoiceReader voices, ISpeechBilling wallet, IPlanService plans, ILanguageCatalog languages,
    SpeechJobPublisher publisher, IFileStorage files, IUnitOfWork unitOfWork, IOptions<SpeechOptions> options, TimeProvider clock,
    ICurrentApiKey apiKeys, ILogger<SpeechService> logger)
{
    private const int MaxPageSize = 50;

    /// <summary>Has room for the title of a text with the language and the number after it.</summary>
    private const int MaxNameLength = 100;

    public int MaxCharacters => options.Value.MaxCharacters;

    public async Task<SpeechJob> CreateAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct)
    {
        await RequireFreeSlotAsync(userId, ct);
        try
        {
            return await OrderAsync(userId, command, ct);
        }
        catch (ConcurrentUpdateException)
        {
            throw new AppException(ErrorKind.Conflict, "too_many_active_jobs", "The text is being voiced or changed.");
        }
    }

    public async Task RequireFreeSlotAsync(Guid userId, CancellationToken ct)
    {
        if (await jobs.CountActiveAsync(userId, ct) >= (await plans.GetLimitsAsync(userId, ct)).ActiveJobs)
        {
            throw new AppException(ErrorKind.Conflict, "too_many_active_jobs", "Wait for the current recordings.");
        }
    }

    /// <summary>Orders a recording without looking at how many are already being made.</summary>
    public async Task<SpeechJob> OrderAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct)
    {
        var words = ValidateText(command.Text);
        await ValidateLanguageAsync(command.Language, ct);
        var project = command.ProjectId is { } projectId
            ? await projects.FindAsync(projectId, userId, ct) ?? throw AppException.NotFound("Project")
            : await projects.GetDefaultAsync(userId, clock.GetUtcNow(), ct);

        if (command.TextId is not null && apiKeys.Key is { CanReadLibrary: false })
        {
            throw new AppException(
                ErrorKind.Forbidden, "library_scope_required", "The key cannot use saved library texts.");
        }

        var voice = await voices.GetAvailableAsync(command.VoiceId, userId, ct);
        var text = await TakeTextAsync(project.Id, command.TextId, words, ct);
        var language = command.Language ?? voice.Language;
        var number = await jobs.GetNextNumberAsync(text.Id, language, ct);
        var job = SpeechJob.Create(
            userId, text, voice.Id, voice.Name, language, number, command.AllowExternal,
            cost: words.Length, clock.GetUtcNow(), apiKeys.Key?.Id);

        switch (await wallet.ChargeAsync(userId, job.Id, job.Cost, job.ApiKeyId, ct))
        {
            case LedgerResult.KeyLimitExceeded:
                throw new AppException(
                    ErrorKind.PaymentRequired, "api_key_token_limit", "The token limit of this API key is used up.");
            case LedgerResult.InsufficientFunds:
                throw new AppException(ErrorKind.PaymentRequired, "insufficient_tokens", "Not enough tokens.");
        }

        await SaveOrRefundAsync(job, ct);
        await PublishAsync(job, ct);
        return job;
    }

    /// <summary>Nothing is saved here: the text and its recording are saved together.</summary>
    private async Task<ProjectText> TakeTextAsync(Guid projectId, Guid? textId, string words, CancellationToken ct)
    {
        var text = textId is { } id
            ? await projects.FindTextAsync(projectId, id, ct) ?? throw AppException.NotFound("Text")
            : await projects.FindTextAsync(projectId, words, ct);
        if (text is null)
        {
            text = ProjectText.Create(projectId, words, clock.GetUtcNow());
            projects.AddText(text);
        }

        text.Change(words);
        text.MarkVoiced(clock.GetUtcNow());
        return text;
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

    /// <summary>From now on the recording is not called after its text any more.</summary>
    public async Task<SpeechJob> RenameAsync(Guid jobId, Guid userId, string name, CancellationToken ct)
    {
        var job = await GetAsync(jobId, userId, ct);
        RequireFinished(job);
        job.Rename(ItemName.Validate(name, MaxNameLength));
        await unitOfWork.SaveChangesAsync(ct);
        return job;
    }

    public async Task DeleteAsync(Guid jobId, Guid userId, CancellationToken ct)
    {
        var job = await GetAsync(jobId, userId, ct);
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

    private async Task ValidateLanguageAsync(string? language, CancellationToken ct)
    {
        if (language is not null && !(await languages.GetAsync(ct)).Translations.Contains(language))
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
            await wallet.RefundAsync(job.UserId, job.Id, job.ApiKeyId, CancellationToken.None);
            throw;
        }
    }

    private async Task PublishAsync(SpeechJob job, CancellationToken ct)
    {
        try
        {
            await publisher.PublishAsync(job, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The job is already saved, so the recovery pass will publish it once the broker is back.
            logger.LogWarning(exception, "Could not publish speech job {JobId}", job.Id);
        }
    }
}
