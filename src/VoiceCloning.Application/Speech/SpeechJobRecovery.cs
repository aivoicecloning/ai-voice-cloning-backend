using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobRecovery : IBackgroundPass;

/// <summary>
/// The database is the source of truth and the broker only speeds things up. This pass republishes jobs whose message
/// was lost or delayed for a retry, and rescues jobs whose worker crashed.
/// </summary>
internal sealed class SpeechJobRecovery(
    ISpeechDispatchRepository jobs, ISpeechFailureHandler failures, ISpeechJobPublisher publisher, ISpeechQueue queue,
    IOptions<SpeechOptions> options, TimeProvider clock, ILogger<SpeechJobRecovery> logger) : ISpeechJobRecovery
{
    private const int BatchSize = 100;

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var abandoned = await jobs.ListStaleAsync(
            SpeechJobStatus.Running, now - options.Value.AbandonedAfter, BatchSize, ct);
        foreach (var job in abandoned)
        {
            await failures.RecoverAbandonedAsync(job, ct);
        }

        var published = await PublishAsync(
            await jobs.ListUnpublishedAsync(now - options.Value.RequeueAfter, BatchSize, ct), ct);
        foreach (var lane in Enum.GetValues<SpeechLane>())
        {
            published += await PublishAsync(await ListLostAsync(lane, now, ct), ct);
        }

        if (abandoned.Count + published > 0)
        {
            logger.LogInformation("Recovery: {Abandoned} abandoned, {Published} published", abandoned.Count, published);
        }
    }

    /// <summary>
    /// While other messages wait, a job most likely just waits for its turn. Publishing it again and again would fill
    /// the queue with duplicates.
    /// </summary>
    private async Task<IReadOnlyList<SpeechJob>> ListLostAsync(SpeechLane lane, DateTimeOffset now, CancellationToken ct)
    {
        var patience = await queue.IsEmptyAsync(lane, ct) ? options.Value.RequeueAfter : options.Value.RepublishAfter;
        return await jobs.ListPublishedAsync(lane, now - patience, BatchSize, ct);
    }

    private async Task<int> PublishAsync(IReadOnlyList<SpeechJob> waiting, CancellationToken ct)
    {
        var published = 0;
        foreach (var job in waiting)
        {
            if (await jobs.TryMarkPublishedAsync(job, clock.GetUtcNow(), ct))
            {
                await publisher.PublishAsync(job, ct);
                published++;
            }
        }

        return published;
    }
}
