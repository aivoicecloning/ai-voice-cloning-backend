using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Api.Contracts;

public sealed record RecordingInfo(Guid Id, SpeechJobStatus Status, string Language, int Cost, string? ErrorCode)
{
    public static RecordingInfo From(SpeechJob job) => new(job.Id, job.Status, job.Language, job.Cost, job.ErrorCode);
}
