using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <summary>
/// The database is the source of truth and the broker only speeds things up. This pass republishes jobs whose message
/// was lost or delayed for a retry, and rescues jobs whose worker crashed.
/// </summary>
public sealed class SpeechJobRecovery(
    ISpeechJobRepository jobs, SpeechJobProcessor processor, ISpeechQueue queue, IOptions<SpeechOptions> options,
    TimeProvider clock, ILogger<SpeechJobRecovery> logger)
{
    private const int BatchSize = 100;

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var abandoned = await jobs.ListStaleAsync(
            SpeechJobStatus.Running, now - options.Value.AbandonedAfter, BatchSize, ct);
        foreach (var job in abandoned)
        {
            await processor.RecoverAbandonedAsync(job, ct);
        }

        var waiting = await jobs.ListStaleAsync(
            SpeechJobStatus.Queued, now - options.Value.RequeueAfter, BatchSize, ct);
        foreach (var job in waiting)
        {
            await queue.EnqueueAsync(job.Id, ct);
        }

        if (abandoned.Count + waiting.Count > 0)
        {
            logger.LogInformation(
                "Recovery: {Abandoned} abandoned, {Waiting} republished", abandoned.Count, waiting.Count);
        }
    }
}
