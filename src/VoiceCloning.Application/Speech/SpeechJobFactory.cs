using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechJobFactory
{
    Task<SpeechJob> PrepareAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}

internal sealed class SpeechJobFactory(
    ISpeechJobRepository jobs, IProjectRepository projects, IProjectTextRepository texts, IVoiceReader voices,
    ILanguageCatalog languages,
    ISpeechTextValidator validator, ICurrentApiKey apiKeys, TimeProvider clock) : ISpeechJobFactory
{
    public async Task<SpeechJob> PrepareAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct)
    {
        var words = validator.ValidateText(command.Text);
        await ValidateLanguageAsync(command.Language, ct);
        var project = command.ProjectId is { } projectId
            ? await projects.FindAsync(projectId, userId, ct) ?? throw AppException.NotFound("Project")
            : await projects.GetDefaultAsync(userId, clock.GetUtcNow(), ct);

        if (command.TextId is not null && apiKeys.Key is { CanReadLibrary: false })
        {
            throw new AppException(
                ErrorKind.Forbidden, "library_scope_required", "The key cannot use saved library texts.");
        }

        var voice = await voices.GetAvailableAsync(command.VoiceId, userId, ct);
        var text = await TakeTextAsync(project.Id, command.TextId, words, ct);
        var language = command.Language ?? voice.Language;
        var number = await jobs.GetNextNumberAsync(text.Id, language, ct);
        return SpeechJob.Create(
            userId, text, voice.Id, voice.Name, language, number, command.AllowExternal,
            cost: words.Length, clock.GetUtcNow(), apiKeys.Key?.Id);
    }

    /// <summary>Nothing is saved here: the text and its recording are saved together.</summary>
    private async Task<ProjectText> TakeTextAsync(Guid projectId, Guid? textId, string words, CancellationToken ct)
    {
        var text = textId is { } id
            ? await texts.FindTextAsync(projectId, id, ct) ?? throw AppException.NotFound("Text")
            : await texts.FindTextAsync(projectId, words, ct);
        if (text is null)
        {
            text = ProjectText.Create(projectId, words, clock.GetUtcNow());
            texts.AddText(text);
        }

        text.Change(words);
        text.MarkVoiced(clock.GetUtcNow());
        return text;
    }

    private async Task ValidateLanguageAsync(string? language, CancellationToken ct)
    {
        if (language is not null && !(await languages.GetAsync(ct)).Translations.Contains(language))
        {
            throw AppException.Validation("language_unsupported", "This language is not supported.");
        }
    }
}
