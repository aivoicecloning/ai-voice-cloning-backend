using System.ComponentModel.DataAnnotations;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed record SessionResponse(
    bool IsGuest, string? Email, string? DisplayName, int Balance, int MaxCharacters, bool IsAdmin);

public sealed record GoogleSignInRequest([Required] string IdToken);

public sealed record TelegramSignInRequest([Required] string IdToken);

public sealed record VoiceResponse(Guid Id, string Name, string Language, bool IsPreset)
{
    public static VoiceResponse From(Voice voice) => new(voice.Id, voice.Name, voice.Language, voice.IsPreset);
}

public sealed class CreateVoiceRequest
{
    [Required] public string Name { get; init; } = "";
    [Required] public string Language { get; init; } = "";
    [Required] public IFormFile Recording { get; init; } = null!;
    public string? Transcript { get; init; }
    public bool ConsentConfirmed { get; init; }
}

public sealed record CreateSpeechRequest(
    Guid VoiceId, [Required] string Text, string? Language, bool AllowExternal, Guid? ProjectId);

public sealed record SpeechResponse(
    Guid Id, Guid ProjectId, string VoiceName, string Text, string? TranslatedText, string Language,
    SpeechJobStatus Status, int Cost, bool UsedFallback, string? ErrorCode, DateTimeOffset CreatedAt)
{
    public static SpeechResponse From(SpeechJob job) => new(
        job.Id, job.ProjectId, job.VoiceName, job.Text, job.TranslatedText, job.Language, job.Status, job.Cost,
        job.UsedFallback, job.ErrorCode, job.CreatedAt);
}

public sealed record ProjectNameRequest([Required] string Name);

public sealed record ProjectResponse(Guid Id, string Name, bool IsDefault)
{
    public static ProjectResponse From(Project project) => new(project.Id, project.Name, project.IsDefault);
}

public sealed record TextRequest([Required] string Text);

public sealed record MergeTextsRequest([Required] IReadOnlyList<Guid> TextIds);

public sealed record VoiceTextsRequest(
    [Required] IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool AllowExternal);

public sealed record ProjectTextResponse(Guid Id, string Text, DateTimeOffset CreatedAt)
{
    public static ProjectTextResponse From(ProjectText text) => new(text.Id, text.Text, text.CreatedAt);
}

public sealed record CreateOrderRequest([Required] string PackageId, [Required] string ReturnPath);

public sealed record CheckoutResponse(Guid OrderId, Uri Url);

public sealed record TrackEventRequest(
    [Required] string Name, [Required] string Path, string? Locale, string? Referrer, Guid VisitorId);
