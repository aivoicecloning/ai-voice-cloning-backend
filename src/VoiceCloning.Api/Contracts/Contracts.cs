using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed record SessionResponse(
    bool IsGuest, string? Email, string? DisplayName, int Balance, int MaxCharacters, bool IsAdmin,
    SubscriptionView? Subscription, Guid AccountId, bool TrainingIncluded, IReadOnlyList<Guid> ActiveTrainingVoiceIds);

/// <summary>One of the two. Google gives an ID token to its own offer and an access token to our button.</summary>
public sealed record GoogleSignInRequest(string? IdToken, string? AccessToken);

public sealed record TelegramSignInRequest([Required] string IdToken);

public sealed record VoiceResponse(Guid Id, string Name, string Language, bool IsPreset, bool IsTrained)
{
    public static VoiceResponse From(Voice voice) => new(voice.Id, voice.Name, voice.Language, voice.IsPreset, voice.AdapterKey is not null);
}

public sealed class TrainVoiceRequest
{
    [Required] public IFormFile Recording { get; init; } = null!;
    public bool ConsentConfirmed { get; init; }
}

public sealed record VoiceTrainingResponse(Guid Id, VoiceTrainingStatus Status, string? ErrorCode, DateTimeOffset CreatedAt)
{
    public static VoiceTrainingResponse From(VoiceTraining training) =>
        new(training.Id, training.Status, training.ErrorCode, training.CreatedAt);
}

/// <param name="IsAllowed">The person may start a training now.</param>
public sealed record VoiceTrainingStateResponse(bool IsAllowed, VoiceTrainingResponse? Latest, string? UnavailableCode)
{
    public static VoiceTrainingStateResponse From(VoiceTrainingState state) =>
        new(state.IsAllowed, state.Latest is { } training ? VoiceTrainingResponse.From(training) : null, state.UnavailableCode);
}

public sealed class CreateVoiceRequest
{
    [Required] public string Name { get; init; } = "";
    [Required] public string Language { get; init; } = "";
    [Required] public IFormFile Recording { get; init; } = null!;
    public string? Transcript { get; init; }
    public bool ConsentConfirmed { get; init; }

    public CreateVoiceCommand ToCommand(Guid userId, Stream recording) =>
        new(userId, Name, Language, recording, Transcript, ConsentConfirmed);
}

public sealed record CreateSpeechRequest(
    Guid VoiceId, [Required] string Text, string? Language, bool AllowExternal, Guid? ProjectId, Guid? TextId);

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

/// <summary>For a project, a text or a recording.</summary>
public sealed record NameRequest([Required] string Name);

public sealed record ProjectResponse(Guid Id, string Name, bool IsDefault)
{
    public static ProjectResponse From(Project project) => new(project.Id, project.Name, project.IsDefault);
}

/// <param name="Version">
/// Another one after every change of the texts or the recordings. An app that keeps them loads them again only then.
/// </param>
public sealed record ProjectInListResponse(Guid Id, string Name, bool IsDefault, string Version)
{
    public static ProjectInListResponse From(ProjectInList item) => new(
        item.Project.Id, item.Project.Name, item.Project.IsDefault,
        item.Version.ToString(CultureInfo.InvariantCulture));
}

public sealed record TextRequest([Required] string Text);

public sealed record MergeTextsRequest([Required] IReadOnlyList<Guid> TextIds);

public sealed record VoiceTextsRequest(
    [Required] IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool AllowExternal, bool Again);

public sealed record ProjectTextResponse(Guid Id, string? Name, string Text, DateTimeOffset CreatedAt)
{
    public static ProjectTextResponse From(ProjectText text) => new(text.Id, text.Name, text.Text, text.CreatedAt);
}

public sealed record TextRecordingResponse(
    Guid Id, string VoiceName, string Language, SpeechJobStatus Status, DateTimeOffset CreatedAt);

public sealed record TextWithRecordingsResponse(
    Guid Id, string? Name, string Text, DateTimeOffset CreatedAt, IEnumerable<TextRecordingResponse> Recordings)
{
    public static TextWithRecordingsResponse From(TextWithRecordings item) => new(
        item.Text.Id, item.Text.Name, item.Text.Text, item.Text.CreatedAt, item.Recordings.Select(job =>
            new TextRecordingResponse(job.Id, job.VoiceName, job.Language, job.Status, job.CreatedAt)));
}

/// <param name="Email">Needed when the account has none or the payment system refuses the one it has.</param>
public sealed record CreateOrderRequest(
    [Required] string PackageId, [Required, MaxLength(300)] string ReturnPath, string? Email,
    [MaxLength(10)] string? Locale, string? PromoCode = null, [MaxLength(3)] string? Currency = null);

public sealed record CheckoutResponse(Guid OrderId, Uri Url);

public sealed record TrackEventRequest(
    [Required] string Name, [Required] string Path, string? Locale, string? Referrer, Guid VisitorId);

/// <param name="Email">Needed when the account has none.</param>
public sealed record SupportRequest(
    [Required] string Subject, [Required] string Message, string? Email, IFormFile[]? Images);

/// <param name="Images">How many there are.</param>
public sealed record SupportMessageResponse(Guid Id, string Email, string Subject, string Text, int Images, DateTimeOffset CreatedAt);

/// <param name="Country">Two letters, or null when it is not known.</param>
public sealed record RegionResponse(string? Country);
