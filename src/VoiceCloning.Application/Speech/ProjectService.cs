using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public sealed record VoiceTextsCommand(
    IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool AllowExternal);

public sealed class ProjectService(
    IProjectRepository projects, SpeechService speech, WalletService wallet, IUnitOfWork unitOfWork,
    IOptions<SpeechOptions> options, TimeProvider clock)
{
    private const int MaxNameLength = 60;

    /// <summary>What stands between merged texts: the voice makes a pause there.</summary>
    private const string Paragraph = "\n\n";

    /// <summary>The default project goes first, then the newest ones.</summary>
    public async Task<IReadOnlyList<Project>> ListAsync(Guid userId, CancellationToken ct)
    {
        await projects.GetDefaultAsync(userId, clock.GetUtcNow(), ct);
        return await projects.ListAsync(userId, ct);
    }

    public async Task<Project> CreateAsync(Guid userId, string name, CancellationToken ct)
    {
        var project = Project.Create(userId, Validate(name), clock.GetUtcNow());
        if (await projects.CountAsync(userId, ct) >= options.Value.MaxProjectsPerUser)
        {
            throw new AppException(ErrorKind.Conflict, "project_limit_reached", "Delete a project before adding another.");
        }

        projects.Add(project);
        await unitOfWork.SaveChangesAsync(ct);
        return project;
    }

    public async Task<Project> RenameAsync(Guid id, Guid userId, string name, CancellationToken ct)
    {
        var project = await GetAsync(id, userId, ct);
        RequireNotDefault(project);
        project.Rename(Validate(name));
        await unitOfWork.SaveChangesAsync(ct);
        return project;
    }

    /// <summary>Deletes the project with all its texts and recordings.</summary>
    public async Task DeleteAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var project = await GetAsync(id, userId, ct);
        RequireNotDefault(project);
        await speech.DeleteProjectAsync(project.Id, userId, ct);
        projects.Remove(project);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>Saves a text for later. It costs nothing until it is voiced.</summary>
    public async Task<ProjectText> AddTextAsync(Guid id, Guid userId, string text, CancellationToken ct)
    {
        var project = await GetAsync(id, userId, ct);
        var saved = ProjectText.Create(project.Id, speech.ValidateText(text), clock.GetUtcNow());
        projects.AddText(saved);
        await unitOfWork.SaveChangesAsync(ct);
        return saved;
    }

    public async Task<IReadOnlyList<ProjectText>> ListTextsAsync(Guid id, Guid userId, CancellationToken ct) =>
        await projects.ListTextsAsync((await GetAsync(id, userId, ct)).Id, ct);

    public async Task<ProjectText> ChangeTextAsync(
        Guid id, Guid textId, Guid userId, string text, CancellationToken ct)
    {
        var saved = (await FindTextsAsync(id, userId, [textId], ct))[0];
        saved.Change(speech.ValidateText(text));
        await SaveTextsAsync(ct);
        return saved;
    }

    public async Task DeleteTextAsync(Guid id, Guid textId, Guid userId, CancellationToken ct)
    {
        projects.RemoveText((await FindTextsAsync(id, userId, [textId], ct))[0]);
        await SaveTextsAsync(ct);
    }

    /// <summary>Joins the texts, in the order they were added, into the first of them.</summary>
    public async Task<ProjectText> MergeTextsAsync(
        Guid id, Guid userId, IReadOnlyList<Guid> textIds, CancellationToken ct)
    {
        var texts = await FindTextsAsync(id, userId, textIds, ct);
        var first = texts[0];
        first.Change(speech.ValidateText(string.Join(Paragraph, texts.Select(text => text.Text))));
        foreach (var text in texts.Skip(1))
        {
            projects.RemoveText(text);
        }

        await SaveTextsAsync(ct);
        return first;
    }

    /// <summary>
    /// Orders a recording for every text. A voiced text leaves the project in the same transaction that saves its
    /// recording, so repeated clicks cannot voice it twice. Nothing starts when the tokens are not enough for all.
    /// </summary>
    public async Task<IReadOnlyList<SpeechJob>> VoiceTextsAsync(
        Guid id, Guid userId, VoiceTextsCommand command, CancellationToken ct)
    {
        var texts = await FindTextsAsync(id, userId, command.TextIds, ct);
        await speech.RequireFreeSlotAsync(userId, ct);
        if (await wallet.GetBalanceAsync(userId, ct) < texts.Sum(text => text.Text.Length))
        {
            throw new AppException(ErrorKind.PaymentRequired, "insufficient_tokens", "Not enough tokens.");
        }

        List<SpeechJob> jobs = [];
        foreach (var text in texts)
        {
            projects.RemoveText(text);
            var order = new CreateSpeechCommand(
                command.VoiceId, text.Text, command.Language, command.AllowExternal, id);
            try
            {
                jobs.Add(await speech.OrderAsync(userId, order, ct));
            }
            catch (ConcurrentUpdateException)
            {
                throw AppException.NotFound("Text");
            }
        }

        return jobs;
    }

    /// <summary>The recordings must be deleted before.</summary>
    public Task DeleteAllAsync(Guid userId, CancellationToken ct) => projects.DeleteAllAsync(userId, ct);

    private async Task<Project> GetAsync(Guid id, Guid userId, CancellationToken ct) =>
        await projects.FindAsync(id, userId, ct) ?? throw AppException.NotFound("Project");

    /// <summary>Returns the texts in the order they were added.</summary>
    private async Task<IReadOnlyList<ProjectText>> FindTextsAsync(
        Guid id, Guid userId, IReadOnlyList<Guid> textIds, CancellationToken ct)
    {
        var wanted = textIds.ToHashSet();
        if (wanted.Count == 0 || wanted.Count > options.Value.MaxTextsAtOnce)
        {
            throw AppException.Validation(
                "text_count_invalid", $"Choose from 1 to {options.Value.MaxTextsAtOnce} texts.");
        }

        var found = (await ListTextsAsync(id, userId, ct)).Where(text => wanted.Contains(text.Id)).ToList();
        return found.Count == wanted.Count ? found : throw AppException.NotFound("Text");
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

    private static string Validate(string name)
    {
        var trimmed = name.Trim();
        return trimmed.Length is > 0 and <= MaxNameLength
            ? trimmed
            : throw AppException.Validation(
                "project_name_invalid", $"The name must have 1 to {MaxNameLength} characters.");
    }

    private static void RequireNotDefault(Project project)
    {
        if (project.IsDefault)
        {
            throw new AppException(
                ErrorKind.Conflict, "default_project", "The default project cannot be renamed or deleted.");
        }
    }
}
