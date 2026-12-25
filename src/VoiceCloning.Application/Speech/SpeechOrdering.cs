using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <param name="Language">Language to speak in; null means the language of the voice.</param>
/// <param name="ProjectId">Null means the default project.</param>
/// <param name="TextId">
/// The text of the project to voice, which gets the new words. Null means the text with the same words, or a new one.
/// </param>
public sealed record CreateSpeechCommand(
    Guid VoiceId, string Text, string? Language, bool AllowExternal, Guid? ProjectId, Guid? TextId = null);

public interface ISpeechOrdering
{
    Task<SpeechJob> CreateAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}

internal interface ISpeechSubmission
{
    Task<SpeechJob> OrderAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}

internal sealed class SpeechOrdering(
    ISpeechJobFactory factory, ISpeechCapacityPolicy capacity, ISpeechBilling wallet, ISpeechJobRepository jobs,
    ISpeechJobPublisher publisher, IUnitOfWork unitOfWork, ILogger<SpeechOrdering> logger) : ISpeechOrdering, ISpeechSubmission
{
    public async Task<SpeechJob> CreateAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct)
    {
        await capacity.RequireFreeSlotAsync(userId, ct);
        try
        {
            return await OrderAsync(userId, command, ct);
        }
        catch (ConcurrentUpdateException)
        {
            throw new AppException(ErrorKind.Conflict, "too_many_active_jobs", "The text is being voiced or changed.");
        }
    }

    /// <summary>Orders a recording without looking at how many are already being made.</summary>
    public async Task<SpeechJob> OrderAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct)
    {
        var job = await factory.PrepareAsync(userId, command, ct);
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
