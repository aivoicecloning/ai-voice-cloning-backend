using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechFailureHandler
{
    Task RecoverAbandonedAsync(SpeechJob job, CancellationToken ct);
    Task HandleFailureAsync(
        SpeechJob job, string errorCode, bool isTransient, Exception? exception, CancellationToken ct);
}

internal sealed class SpeechFailureHandler(
    ISpeechBilling wallet, IWebhookEventWriter webhooks, IUnitOfWork unitOfWork,
    IOptions<SpeechOptions> options, TimeProvider clock, ILogger<SpeechFailureHandler> logger) : ISpeechFailureHandler
{
    /// <summary>Gives up on a job whose worker disappeared, or puts it back when attempts remain.</summary>
    public Task RecoverAbandonedAsync(SpeechJob job, CancellationToken ct) =>
        HandleFailureAsync(job, "generation_failed", isTransient: true, exception: null, ct);

    public async Task HandleFailureAsync(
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
