using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

/// <param name="Name">Null until the person names the recording. Until then the next two and the language make its name.</param>
/// <param name="Title">What the text is called now.</param>
/// <param name="Number">Counts the recordings of the text in this language.</param>
public sealed record SpeechResponse(
    Guid Id, Guid ProjectId, Guid TextId, string? Name, string Title, int Number, string VoiceName, string Text,
    string? TranslatedText, string Language, SpeechJobStatus Status, int Cost, bool UsedFallback, string? ErrorCode,
    DateTimeOffset CreatedAt)
{
    public static SpeechResponse From(SpeechJob job) => new(
        job.Id, job.ProjectId, job.TextId, job.Name, job.Source!.Title, job.Number, job.VoiceName, job.Text,
        job.TranslatedText, job.Language, job.Status, job.Cost, job.UsedFallback, job.ErrorCode, job.CreatedAt);
}
