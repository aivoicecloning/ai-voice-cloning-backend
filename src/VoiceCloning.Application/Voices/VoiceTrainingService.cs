using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

/// <param name="IsAllowed">The person may start a training now.</param>
public sealed record VoiceTrainingState(bool IsAllowed, VoiceTraining? Latest);

public interface IVoiceTrainingService
{
    Task<VoiceTrainingState> GetAsync(Guid voiceId, Guid userId, bool isUnlimited, CancellationToken ct);
    Task<VoiceTraining> StartAsync(
        Guid voiceId, Guid userId, Stream recording, bool consentConfirmed, bool isUnlimited, CancellationToken ct);
    Task CancelAsync(Guid voiceId, Guid userId, CancellationToken ct);
}

public interface ITrainingCleanup
{
    Task DeleteAllAsync(Voice voice, CancellationToken ct);
}

/// <summary>What a person does with the training of a voice. The work itself goes on in <see cref="VoiceTrainingPass"/>.</summary>
internal sealed class VoiceTrainingService(
    IVoiceRepository voices, IVoiceTrainingRepository trainings, ITrainingFiles files, ITrainingGateway gateway,
    IPlanService plans, IUnitOfWork unitOfWork, TimeProvider clock, ICurrentApiKey apiKeys, IWebhookEventWriter webhooks,
    ILogger<VoiceTrainingService> logger) : IVoiceTrainingService, ITrainingCleanup
{
    private static readonly TimeSpan Period = TimeSpan.FromDays(30);

    /// <param name="isUnlimited">For those who look after the service.</param>
    public async Task<VoiceTrainingState> GetAsync(Guid voiceId, Guid userId, bool isUnlimited, CancellationToken ct)
    {
        await FindVoiceAsync(voiceId, userId, ct);
        var latest = await trainings.FindLatestAsync(voiceId, ct);
        if (latest is not null && !apiKeys.CanRead(latest.ApiKeyId))
        {
            throw AppException.NotFound("Training");
        }

        return new VoiceTrainingState(
            files.IsEnabled && gateway.IsEnabled && (isUnlimited || await HasQuotaAsync(
                userId, (await plans.GetLimitsAsync(userId, ct)).Trainings, ct)),
            latest);
    }

    public async Task<VoiceTraining> StartAsync(
        Guid voiceId, Guid userId, Stream recording, bool consentConfirmed, bool isUnlimited, CancellationToken ct)
    {
        if (!files.IsEnabled || !gateway.IsEnabled)
        {
            throw new AppException(ErrorKind.Unavailable, "training_unavailable", "Voices cannot be trained now.");
        }

        if (!consentConfirmed)
        {
            throw AppException.Validation("consent_required", "Confirm that you may use this voice.");
        }

        var voice = await FindVoiceAsync(voiceId, userId, ct);
        if (await trainings.FindLatestAsync(voiceId, ct) is { IsFinished: false })
        {
            throw new AppException(ErrorKind.Conflict, "training_in_progress", "This voice is being trained already.");
        }

        var limit = isUnlimited ? int.MaxValue : (await plans.GetLimitsAsync(userId, ct)).Trainings;
        if (!isUnlimited && !await HasQuotaAsync(userId, limit, ct))
        {
            throw new AppException(
                ErrorKind.PaymentRequired, "training_limit_reached", "No trainings are left in this plan.");
        }

        var training = VoiceTraining.Create(voice, userId, clock.GetUtcNow(), apiKeys.Key?.Id);
        await files.SaveAsync(training.RecordingKey, recording, ct);
        try
        {
            if (!await trainings.TryAddWithinQuotaAsync(training, limit, clock.GetUtcNow() - Period, ct))
            {
                await DeleteUploadQuietlyAsync(training);
                if (await trainings.FindLatestAsync(voiceId, ct) is { IsFinished: false })
                {
                    throw new AppException(ErrorKind.Conflict, "training_in_progress", "This voice is being trained already.");
                }
                throw new AppException(
                    ErrorKind.PaymentRequired, "training_limit_reached", "No trainings are left in this plan.");
            }
        }
        catch (ConcurrentUpdateException)
        {
            await DeleteUploadQuietlyAsync(training);
            throw new AppException(ErrorKind.Conflict, "training_in_progress", "This voice is being trained already.");
        }
        logger.LogInformation("Training {TrainingId} of voice {VoiceId} ordered", training.Id, voiceId);
        return training;
    }

    public async Task CancelAsync(Guid voiceId, Guid userId, CancellationToken ct)
    {
        await FindVoiceAsync(voiceId, userId, ct);
        if (await trainings.FindLatestAsync(voiceId, ct) is not { IsFinished: false } training
            || (apiKeys.Key is { CanManage: false } key && training.ApiKeyId != key.Id))
        {
            throw AppException.NotFound("Training");
        }

        await StopAsync(training, ct);
    }

    /// <summary>Before a voice is deleted. A recording of a person must not stay behind.</summary>
    public async Task DeleteAllAsync(Voice voice, CancellationToken ct)
    {
        foreach (var training in await trainings.ListAsync(voice.Id, ct))
        {
            if (!training.IsFinished)
            {
                await StopAsync(training, ct);
            }

            await files.DeleteAsync(training.AdapterKey, ct);
            trainings.Remove(training);
        }
    }

    private async Task StopAsync(VoiceTraining training, CancellationToken ct)
    {
        if (training.ExternalId is { } externalId)
        {
            await gateway.CancelTrainingAsync(externalId, ct);
        }

        training.Cancel(clock.GetUtcNow());
        await webhooks.NotifyAsync(training.ApiKeyId, training.UserId, WebhookEvents.VoiceTrainingCancelled, new
        {
            trainingId = training.Id,
            voiceId = training.VoiceId,
            status = "cancelled",
        }, ct);
        await unitOfWork.SaveChangesAsync(ct);
        await files.DeleteAsync(training.RecordingKey, ct);
        await files.DeleteAsync(training.ResultKey, ct);
    }

    private async Task DeleteUploadQuietlyAsync(VoiceTraining training)
    {
        try
        {
            await files.DeleteAsync(training.RecordingKey, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Recording of refused training {TrainingId} could not be deleted", training.Id);
        }
    }

    private async Task<bool> HasQuotaAsync(Guid userId, int limit, CancellationToken ct) =>
        await trainings.CountAsync(userId, clock.GetUtcNow() - Period, ct) < limit;

    private async Task<Voice> FindVoiceAsync(Guid voiceId, Guid userId, CancellationToken ct)
    {
        var voice = await voices.FindAsync(voiceId, ct);
        return voice?.OwnerId == userId ? voice : throw AppException.NotFound("Voice");
    }
}
