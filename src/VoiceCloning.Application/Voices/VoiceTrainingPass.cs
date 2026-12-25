using System.Text.Json;
using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceTrainingPass
{
    Task RunAsync(CancellationToken ct);
}

/// <summary>
/// Moves every unfinished training one step on: orders it, looks how it is going, takes the result. All state is in the
/// database, so a restart of the worker loses nothing and the rented GPU works on meanwhile.
/// </summary>
internal sealed class VoiceTrainingPass(
    IVoiceTrainingRepository trainings, IVoiceRepository voices, ITrainingFiles files, ITrainingGateway gateway,
    IWebhookEventWriter webhooks, IUnitOfWork unitOfWork, TimeProvider clock, ILogger<VoiceTrainingPass> logger) : IVoiceTrainingPass
{
    private const string FailedCode = "training_failed";

    /// <summary>Longer than a job may run, because it leaves its files at the very end.</summary>
    private static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(6);
    private static readonly TimeSpan QueuePatience = TimeSpan.FromHours(24);
    private static readonly TimeSpan OrderPatience = TimeSpan.FromMinutes(5);

    public async Task RunAsync(CancellationToken ct)
    {
        foreach (var training in await trainings.ListUnfinishedAsync(ct))
        {
            try
            {
                await (training.Status is VoiceTrainingStatus.Queued ? OrderAsync(training, ct) : FollowAsync(training, ct));
            }
            catch (ConcurrentUpdateException)
            {
                logger.LogInformation("Training {TrainingId} was changed by somebody else", training.Id);
                continue;
            }
            catch (VoiceGatewayException exception) when (!exception.IsTransient)
            {
                logger.LogWarning(exception, "Training {TrainingId} cannot continue", training.Id);
                await FailAsync(training, FailedCode, ct);
            }
            catch (VoiceGatewayException exception)
            {
                logger.LogWarning(exception, "Training {TrainingId} will be looked at again", training.Id);
            }
        }
    }

    private async Task OrderAsync(VoiceTraining training, CancellationToken ct)
    {
        if (clock.GetUtcNow() - training.CreatedAt > QueuePatience)
        {
            await FailAsync(training, "training_unavailable", ct);
            return;
        }

        training.Start(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
        try
        {
            training.Accept(await gateway.StartTrainingAsync(
                new TrainingRequest(
                    training.Language, files.GetReadLink(training.RecordingKey, LinkLifetime),
                    files.GetWriteLink(training.AdapterKey, LinkLifetime),
                    files.GetWriteLink(training.ResultKey, LinkLifetime)), ct));
            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrentUpdateException)
            {
                if (training.ExternalId is { } unordered)
                {
                    try
                    {
                        await gateway.CancelTrainingAsync(unordered, CancellationToken.None);
                    }
                    catch (VoiceGatewayException exception)
                    {
                        logger.LogWarning(exception, "Unsaved training order {ExternalId} could not be cancelled", unordered);
                    }
                }
                throw;
            }
            logger.LogInformation("Training {TrainingId} runs as {ExternalId}", training.Id, training.ExternalId);
        }
        catch (VoiceGatewayException exception) when (exception.IsTransient)
        {
            logger.LogWarning(exception, "Training {TrainingId} waits", training.Id);
            training.ReturnToQueue(clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(ct);
        }
    }

    private async Task FollowAsync(VoiceTraining training, CancellationToken ct)
    {
        if (training.ExternalId is not { } externalId)
        {
            // The worker stopped between the order and its confirmation. It is not known whether a GPU was rented.
            if (clock.GetUtcNow() - training.UpdatedAt > OrderPatience)
            {
                await FailAsync(training, FailedCode, ct);
            }

            return;
        }

        var status = await gateway.GetTrainingStatusAsync(externalId, ct);
        if (status is TrainingStatus.Queued or TrainingStatus.Running)
        {
            return;
        }

        var error = await ReadErrorAsync(training, ct);
        if (status is not TrainingStatus.Completed || error is not null)
        {
            await FailAsync(training, error ?? FailedCode, ct);
            return;
        }

        var voice = await voices.FindAsync(training.VoiceId, ct);
        var previous = voice?.AdapterKey;
        voice?.UseAdapter(training.AdapterKey);
        training.Complete(clock.GetUtcNow());
        await webhooks.NotifyAsync(training.ApiKeyId, training.UserId, WebhookEvents.VoiceTrainingCompleted, new
        {
            trainingId = training.Id,
            voiceId = training.VoiceId,
            status = "completed",
        }, ct);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Training {TrainingId} completed", training.Id);
        await DeleteInputAsync(training, ct);
        if (previous is not null)
        {
            await files.DeleteAsync(previous, ct);
        }
    }

    private async Task<string?> ReadErrorAsync(VoiceTraining training, CancellationToken ct)
    {
        try
        {
            await using var content = await files.OpenReadAsync(training.ResultKey, ct);
            var result = await JsonSerializer.DeserializeAsync<Result>(content, JsonSerializerOptions.Web, ct);
            return result?.Status == "completed" ? null : result?.Error ?? FailedCode;
        }
        catch (Exception exception) when (exception is FileNotFoundException or JsonException)
        {
            return FailedCode;
        }
    }

    private async Task FailAsync(VoiceTraining training, string code, CancellationToken ct)
    {
        training.Fail(code, clock.GetUtcNow());
        await webhooks.NotifyAsync(training.ApiKeyId, training.UserId, WebhookEvents.VoiceTrainingFailed, new
        {
            trainingId = training.Id,
            voiceId = training.VoiceId,
            status = "failed",
            errorCode = code,
        }, ct);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogWarning("Training {TrainingId} failed with {ErrorCode}", training.Id, code);
        await DeleteInputAsync(training, ct);
        await files.DeleteAsync(training.AdapterKey, ct);
    }

    private async Task DeleteInputAsync(VoiceTraining training, CancellationToken ct)
    {
        await files.DeleteAsync(training.RecordingKey, ct);
        await files.DeleteAsync(training.ResultKey, ct);
    }

    private sealed record Result(string? Status, string? Error);
}
