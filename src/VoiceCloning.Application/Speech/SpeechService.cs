using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <param name="Language">Language to speak in; null keeps the language of the voice and skips translation.</param>
public sealed record CreateSpeechCommand(Guid VoiceId, string Text, string? Language, bool AllowExternal);

public sealed class SpeechService(
    ISpeechJobRepository jobs, VoiceService voices, WalletService wallet, LanguageCatalog languages, ISpeechQueue queue,
    IFileStorage files, IUnitOfWork unitOfWork, IOptions<SpeechOptions> options, TimeProvider clock,
    ILogger<SpeechService> logger)
{
    private const int MaxPageSize = 50;

    public int MaxCharactersFor(User? user) =>
        user is null or { IsGuest: true } ? options.Value.GuestMaxCharacters : options.Value.MaxCharacters;

    public async Task<SpeechJob> CreateAsync(User user, CreateSpeechCommand command, CancellationToken ct)
    {
        var text = command.Text.Trim();
        await ValidateAsync(user, text, command.Language, ct);

        var voice = await voices.GetAvailableAsync(command.VoiceId, user.Id, ct);
        var job = SpeechJob.Create(
            user.Id, voice.Id, voice.Name, text, command.Language ?? voice.Language,
            translate: command.Language is not null, command.AllowExternal, cost: text.Length, clock.GetUtcNow());

        if (!await wallet.TryChargeAsync(user.Id, job.Id, job.Cost, ct))
        {
            throw new AppException(ErrorKind.PaymentRequired, "insufficient_tokens", "Not enough tokens.");
        }

        await SaveOrRefundAsync(job, ct);
        await PublishAsync(job.Id, ct);
        return job;
    }

    public Task<Page<SpeechJob>> ListAsync(Guid userId, int skip, int take, CancellationToken ct) =>
        jobs.ListAsync(userId, Math.Max(skip, 0), Math.Clamp(take, 1, MaxPageSize), ct);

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
        if (!job.IsFinished)
        {
            throw new AppException(ErrorKind.Conflict, "job_in_progress", "Wait until the recording is ready.");
        }

        await DeleteAsync(job, ct);
    }

    public async Task DeleteAllAsync(Guid userId, CancellationToken ct)
    {
        foreach (var job in await jobs.ListAllAsync(userId, ct))
        {
            await DeleteAsync(job, ct);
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

    private async Task ValidateAsync(User user, string text, string? language, CancellationToken ct)
    {
        if (text.Length == 0)
        {
            throw AppException.Validation("text_empty", "Enter some text.");
        }

        if (text.Length > MaxCharactersFor(user))
        {
            throw AppException.Validation(
                "text_too_long", $"The text must have at most {MaxCharactersFor(user)} characters.");
        }

        if (language is not null && !(await languages.GetAsync(ct)).Contains(language))
        {
            throw AppException.Validation("language_unsupported", "This language is not supported.");
        }

        if (await jobs.CountActiveAsync(user.Id, ct) >= options.Value.MaxActiveJobs)
        {
            throw new AppException(ErrorKind.Conflict, "too_many_active_jobs", "Wait for the current recordings.");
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
