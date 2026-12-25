using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobPublisher
{
    Task PublishAsync(SpeechJob job, CancellationToken ct);
}

/// <summary>Tells the workers about a job that is already saved as published.</summary>
internal sealed class SpeechJobPublisher(ISpeechDispatchRepository jobs, ISpeechQueue queue) : ISpeechJobPublisher
{
    public async Task PublishAsync(SpeechJob job, CancellationToken ct)
    {
        try
        {
            await queue.EnqueueAsync(job.AllowExternal ? SpeechLane.External : SpeechLane.Own, job.Id, ct);
        }
        catch
        {
            // The recovery pass sends it again.
            await jobs.MarkUnpublishedAsync(job.Id, CancellationToken.None);
            throw;
        }
    }
}
