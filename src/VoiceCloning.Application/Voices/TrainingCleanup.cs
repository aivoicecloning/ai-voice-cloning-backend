using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

internal interface ITrainingCleanup
{
    Task DeleteAllAsync(Voice voice, CancellationToken ct);
    Task StopAsync(VoiceTraining training, CancellationToken ct);
}

internal sealed class TrainingCleanup(
    IVoiceTrainingRepository trainings, ITrainingFiles files, ITrainingGateway gateway,
    IWebhookEventWriter webhooks, IUnitOfWork unitOfWork, TimeProvider clock) : ITrainingCleanup
{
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

    public async Task StopAsync(VoiceTraining training, CancellationToken ct)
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
}
