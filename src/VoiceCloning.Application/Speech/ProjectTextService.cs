using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public sealed record TextWithRecordings(ProjectText Text, IReadOnlyList<SpeechJobSummary> Recordings);

public interface IProjectTextService
{
    Task<ProjectText> AddTextAsync(Guid id, Guid userId, string text, CancellationToken ct);
    Task<IReadOnlyList<TextWithRecordings>> ListTextsAsync(Guid id, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<TextWithRecordings>> ListWaitingTextsAsync(
        Guid id, Guid userId, CancellationToken ct);
    Task<ProjectText> ChangeTextAsync(
        Guid id, Guid textId, Guid userId, string text, CancellationToken ct);
    Task<ProjectText> RenameTextAsync(
        Guid id, Guid textId, Guid userId, string name, CancellationToken ct);
    Task DeleteTextAsync(Guid id, Guid textId, Guid userId, CancellationToken ct);
    Task<ProjectText> MergeTextsAsync(
        Guid id, Guid userId, IReadOnlyList<Guid> textIds, CancellationToken ct);
}

internal sealed class ProjectTextService(
    IProjectTextRepository projects, IProjectLookup lookup, IRecordingRepository jobs, IProjectRecordings recordings,
    ISpeechTextValidator validator, IUnitOfWork unitOfWork, TimeProvider clock) : IProjectTextService
{
    /// <summary>What stands between merged texts: the voice makes a pause there.</summary>
    private const string Paragraph = "\n\n";

    /// <summary>Saves a text for later. It costs nothing until it is voiced.</summary>
    public async Task<ProjectText> AddTextAsync(Guid id, Guid userId, string text, CancellationToken ct)
    {
        var project = await lookup.GetAsync(id, userId, ct);
        var saved = ProjectText.Create(project.Id, validator.ValidateText(text), clock.GetUtcNow());
        projects.AddText(saved);
        await unitOfWork.SaveChangesAsync(ct);
        return saved;
    }

    /// <summary>All texts of the project, with their recordings.</summary>
    public async Task<IReadOnlyList<TextWithRecordings>> ListTextsAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var texts = await lookup.GetTextsAsync(id, userId, ct);
        var recordings = (await jobs.ListSummariesAsync(id, ct)).ToLookup(job => job.TextId);
        return [.. texts.Select(text => new TextWithRecordings(text, [.. recordings[text.Id]]))];
    }

    /// <summary>The texts that have never been voiced.</summary>
    public async Task<IReadOnlyList<TextWithRecordings>> ListWaitingTextsAsync(
        Guid id, Guid userId, CancellationToken ct) =>
        [.. (await lookup.GetTextsAsync(id, userId, ct))
            .Where(text => text.VoicedAt is null)
            .Select(text => new TextWithRecordings(text, []))];

    public async Task<ProjectText> ChangeTextAsync(
        Guid id, Guid textId, Guid userId, string text, CancellationToken ct)
    {
        var saved = (await lookup.FindTextsAsync(id, userId, [textId], ct))[0];
        saved.Change(validator.ValidateText(text));
        await SaveTextsAsync(ct);
        return saved;
    }

    /// <summary>Gives the text a name for lists. The words that are voiced stay the same.</summary>
    public async Task<ProjectText> RenameTextAsync(
        Guid id, Guid textId, Guid userId, string name, CancellationToken ct)
    {
        var text = (await lookup.FindTextsAsync(id, userId, [textId], ct))[0];
        text.Rename(ItemName.ValidateProjectName(name));
        await SaveTextsAsync(ct);
        return text;
    }

    /// <summary>Deletes the text with all its recordings.</summary>
    public async Task DeleteTextAsync(Guid id, Guid textId, Guid userId, CancellationToken ct)
    {
        var text = (await lookup.FindTextsAsync(id, userId, [textId], ct))[0];
        await recordings.DeleteTextAsync(textId, ct);
        projects.RemoveText(text);
        await SaveTextsAsync(ct);
    }

    /// <summary>
    /// Joins the texts, in the order they were added, into the first of them. It also gets the recordings of the others.
    /// </summary>
    public async Task<ProjectText> MergeTextsAsync(
        Guid id, Guid userId, IReadOnlyList<Guid> textIds, CancellationToken ct)
    {
        var texts = await lookup.FindTextsAsync(id, userId, textIds, ct);
        var first = texts[0];
        first.Change(validator.ValidateText(string.Join(Paragraph, texts.Select(text => text.Text))));
        await recordings.MoveAsync([.. texts.Select(text => text.Id)], first, ct);
        foreach (var text in texts.Skip(1))
        {
            projects.RemoveText(text);
        }

        await SaveTextsAsync(ct);
        return first;
    }

    /// <summary>The texts can be changed in another tab at the same moment.</summary>
    private async Task SaveTextsAsync(CancellationToken ct)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrentUpdateException)
        {
            throw AppException.NotFound("Text");
        }
    }
}
