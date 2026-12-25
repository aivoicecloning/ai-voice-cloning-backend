using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobProcessor
{
    Task ProcessAsync(Guid jobId, CancellationToken ct);
    Task RecoverAbandonedAsync(SpeechJob job, CancellationToken ct);
}

/// <summary>Runs one queued job. Duplicate deliveries are harmless: only one worker can start a job.</summary>
internal sealed class SpeechJobProcessor(
    ISpeechJobRepository jobs, IVoiceReader voices, ISpeechGateway gateway, ISpeechBilling wallet, IFileStorage files,
    ITrainingFiles trainingFiles, IWebhookEventWriter webhooks,
    IUnitOfWork unitOfWork, IOptions<SpeechOptions> options, TimeProvider clock, ILogger<SpeechJobProcessor> logger) : ISpeechJobProcessor
{
    /// <summary>A recording may wait long for its turn at the engine.</summary>
    private static readonly TimeSpan AdapterLinkLifetime = TimeSpan.FromHours(6);

    public async Task ProcessAsync(Guid jobId, CancellationToken ct)
    {
        var job = await jobs.FindAsync(jobId, ct);
        if (job is not { Status: SpeechJobStatus.Queued } || !await TryStartAsync(job, ct))
        {
            logger.LogInformation("Speech job {JobId} is already taken or gone", jobId);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await SynthesizeAsync(job, ct);
            logger.LogInformation(
                "Speech job {JobId} completed in {ElapsedMs} ms, {Characters} characters, fallback {UsedFallback}",
                job.Id, stopwatch.ElapsedMilliseconds, job.Cost, job.UsedFallback);
        }
        catch (VoiceGatewayException exception)
        {
            await HandleFailureAsync(job, exception.Code, exception.IsTransient, exception, ct);
        }
        catch (AppException exception)
        {
            await HandleFailureAsync(job, "voice_unavailable", isTransient: false, exception, ct);
        }
    }

    /// <summary>Gives up on a job whose worker disappeared, or puts it back when attempts remain.</summary>
    public Task RecoverAbandonedAsync(SpeechJob job, CancellationToken ct) =>
        HandleFailureAsync(job, "generation_failed", isTransient: true, exception: null, ct);

    private async Task<bool> TryStartAsync(SpeechJob job, CancellationToken ct)
    {
        try
        {
            job.Start(clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }
        catch (ConcurrentUpdateException)
        {
            return false;
        }
    }

    private async Task SynthesizeAsync(SpeechJob job, CancellationToken ct)
    {
        var voice = await voices.GetAvailableAsync(job.VoiceId, job.UserId, ct);
        if (job.TranslatedText is null)
        {
            await TranslateAsync(job, ct);
        }

        await using var sample = await voices.OpenSampleAsync(voice, ct);
        var adapter = voice.AdapterKey is { } key && trainingFiles.IsEnabled
            ? trainingFiles.GetReadLink(key, AdapterLinkLifetime)
            : null;
        var speech = await gateway.SynthesizeAsync(
            new SynthesisRequest(job.SpokenText, job.Language, sample, voice.Transcript, job.AllowExternal, adapter), ct);

        var audioKey = $"speech/{job.UserId}/{job.Id}";
        await files.SaveAsync(audioKey, new MemoryStream(speech.Audio), ct);
        job.Complete(audioKey, speech.ContentType, speech.UsedFallback, clock.GetUtcNow());
        await webhooks.NotifyAsync(job.ApiKeyId, job.UserId, WebhookEvents.SpeechCompleted, new
        {
            jobId = job.Id,
            projectId = job.ProjectId,
            status = "completed",
            language = job.Language,
            cost = job.Cost,
        }, ct);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>Saved at once: the person reads the translation while the voice is still at work.</summary>
    private async Task TranslateAsync(SpeechJob job, CancellationToken ct)
    {
        var translation = await gateway.TranslateAsync(job.Text, job.Language, ct);
        if (translation != job.Text)
        {
            job.SetTranslation(translation);
            await unitOfWork.SaveChangesAsync(ct);
        }
    }

    private async Task HandleFailureAsync(
        SpeechJob job, string errorCode, bool isTransient, Exception? exception, CancellationToken ct)
    {
        var willRetry = isTransient && job.Attempts < options.Value.MaxAttempts;
        logger.LogWarning(
            exception, "Speech job {JobId} attempt {Attempt} failed with {ErrorCode}, retry {WillRetry}",
            job.Id, job.Attempts, errorCode, willRetry);

        if (willRetry)
        {
            job.ReturnToQueue(clock.GetUtcNow());
        }
        else
        {
            // Refund before the final status: if the process dies in between, the refund is not lost.
            await wallet.RefundAsync(job.UserId, job.Id, job.ApiKeyId, ct);
            job.Fail(errorCode, clock.GetUtcNow());
            await webhooks.NotifyAsync(job.ApiKeyId, job.UserId, WebhookEvents.SpeechFailed, new
            {
                jobId = job.Id,
                projectId = job.ProjectId,
                status = "failed",
                language = job.Language,
                cost = job.Cost,
                errorCode = job.ErrorCode,
            }, ct);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
