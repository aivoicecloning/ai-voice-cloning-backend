using VoiceCloning.Application.Speech;

namespace VoiceCloning.Api.Contracts;

public sealed record TextWithRecordingsResponse(
    Guid Id, string? Name, string Text, DateTimeOffset CreatedAt, IEnumerable<TextRecordingResponse> Recordings)
{
    public static TextWithRecordingsResponse From(TextWithRecordings item) => new(
        item.Text.Id, item.Text.Name, item.Text.Text, item.Text.CreatedAt, item.Recordings.Select(job =>
            new TextRecordingResponse(job.Id, job.VoiceName, job.Language, job.Status, job.CreatedAt)));
}
