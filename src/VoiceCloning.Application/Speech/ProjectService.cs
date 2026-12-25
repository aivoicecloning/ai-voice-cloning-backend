using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <param name="Again">Also voices the texts that already have recordings.</param>
public sealed record VoiceTextsCommand(
    IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool AllowExternal, bool Again);

public sealed record TextWithRecordings(ProjectText Text, IReadOnlyList<SpeechJobSummary> Recordings);

public sealed class ProjectService(
    IProjectRepository projects, ISpeechJobRepository jobs, IProjectRecordings recordings,
    ISpeechSubmission speech, ISpeechTextValidator validator, ISpeechCapacityPolicy capacity,
    IWalletReader wallet, IPlanService plans, IUnitOfWork unitOfWork,
    IOptions<SpeechOptions> options, TimeProvider clock, ICurrentApiKey apiKeys, IApiKeyRepository apiKeyStore)
{
    private const int MaxNameLength = 60;

    /// <summary>What stands between merged texts: the voice makes a pause there.</summary>
    private const string Paragraph = "\n\n";

    /// <summary>The default project goes first, then the newest ones.</summary>
    public async Task<IReadOnlyList<ProjectInList>> ListAsync(Guid userId, CancellationToken ct)
    {
        var list = await projects.ListAsync(userId, ct);
        if (list is [{ Project.IsDefault: true }, ..])
        {
            return list;
        }

        await projects.GetDefaultAsync(userId, clock.GetUtcNow(), ct);
        return await projects.ListAsync(userId, ct);
    }

    public async Task<Project> CreateAsync(Guid userId, string name, CancellationToken ct)
    {
        var project = Project.Create(userId, Validate(name), clock.GetUtcNow());
        if (await projects.CountAsync(userId, ct) >= (await plans.GetLimitsAsync(userId, ct)).Projects)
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
        await recordings.DeleteProjectAsync(project.Id, ct);
        projects.Remove(project);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>Saves a text for later. It costs nothing until it is voiced.</summary>
    public async Task<ProjectText> AddTextAsync(Guid id, Guid userId, string text, CancellationToken ct)
    {
        var project = await GetAsync(id, userId, ct);
        var saved = ProjectText.Create(project.Id, validator.ValidateText(text), clock.GetUtcNow());
        projects.AddText(saved);
        await unitOfWork.SaveChangesAsync(ct);
        return saved;
    }

    /// <summary>All texts of the project, with their recordings.</summary>
    public async Task<IReadOnlyList<TextWithRecordings>> ListTextsAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var texts = await GetTextsAsync(id, userId, ct);
        var recordings = (await jobs.ListSummariesAsync(id, ct)).ToLookup(job => job.TextId);
        return [.. texts.Select(text => new TextWithRecordings(text, [.. recordings[text.Id]]))];
    }

    /// <summary>The texts that have never been voiced.</summary>
    public async Task<IReadOnlyList<TextWithRecordings>> ListWaitingTextsAsync(
        Guid id, Guid userId, CancellationToken ct) =>
        [.. (await GetTextsAsync(id, userId, ct))
            .Where(text => text.VoicedAt is null)
            .Select(text => new TextWithRecordings(text, []))];

    public async Task<ProjectText> ChangeTextAsync(
        Guid id, Guid textId, Guid userId, string text, CancellationToken ct)
    {
        var saved = (await FindTextsAsync(id, userId, [textId], ct))[0];
        saved.Change(validator.ValidateText(text));
        await SaveTextsAsync(ct);
        return saved;
    }

    /// <summary>Gives the text a name for lists. The words that are voiced stay the same.</summary>
    public async Task<ProjectText> RenameTextAsync(
        Guid id, Guid textId, Guid userId, string name, CancellationToken ct)
    {
        var text = (await FindTextsAsync(id, userId, [textId], ct))[0];
        text.Rename(Validate(name));
        await SaveTextsAsync(ct);
        return text;
    }

    /// <summary>Deletes the text with all its recordings.</summary>
    public async Task DeleteTextAsync(Guid id, Guid textId, Guid userId, CancellationToken ct)
    {
        var text = (await FindTextsAsync(id, userId, [textId], ct))[0];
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
        var texts = await FindTextsAsync(id, userId, textIds, ct);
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

    /// <summary>
    /// Orders a recording for every text. A text is marked as voiced in the same transaction that saves its first
    /// recording, so repeated clicks cannot voice it twice. Nothing starts when the tokens are not enough for all.
    /// </summary>
    public async Task<IReadOnlyList<SpeechJob>> VoiceTextsAsync(
        Guid id, Guid userId, VoiceTextsCommand command, CancellationToken ct)
    {
        var texts = await FindTextsAsync(id, userId, command.TextIds, ct);
        if (!command.Again && texts.Any(text => text.VoicedAt is not null))
        {
            throw AppException.NotFound("Text");
        }

        if (texts.Count > 1)
        {
            await plans.RequireSeveralTextsAsync(userId, ct);
        }

        await capacity.RequireFreeSlotAsync(userId, ct);
        var cost = texts.Sum(text => text.Text.Length);
        if (await wallet.GetBalanceAsync(userId, ct) < cost)
        {
            throw new AppException(ErrorKind.PaymentRequired, "insufficient_tokens", "Not enough tokens.");
        }

        await RequireKeyTokensAsync(userId, cost, ct);

        List<SpeechJob> jobs = [];
        foreach (var text in texts)
        {
            var order = new CreateSpeechCommand(
                command.VoiceId, text.Text, command.Language, command.AllowExternal, id, text.Id);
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

    /// <summary>
    /// A batch must not stop after its first recordings when the key limit is already too small. The charge of every
    /// recording is still atomic, because other requests of the same key can spend tokens at the same time.
    /// </summary>
    private async Task RequireKeyTokensAsync(Guid userId, int cost, CancellationToken ct)
    {
        if (apiKeys.Key is not { TokenLimit: { } limit } contextKey)
        {
            return;
        }

        var key = await apiKeyStore.FindByIdAsync(contextKey.Id, ct);
        if (key?.UserId != userId || key.TokensSpent - key.TokensRefunded + cost > limit)
        {
            throw new AppException(
                ErrorKind.PaymentRequired, "api_key_token_limit", "The token limit of this API key is used up.");
        }
    }

    private async Task<Project> GetAsync(Guid id, Guid userId, CancellationToken ct) =>
        await projects.FindAsync(id, userId, ct) ?? throw AppException.NotFound("Project");

    private async Task<IReadOnlyList<ProjectText>> GetTextsAsync(Guid id, Guid userId, CancellationToken ct) =>
        await projects.ListTextsAsync((await GetAsync(id, userId, ct)).Id, ct);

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

        var found = (await GetTextsAsync(id, userId, ct)).Where(text => wanted.Contains(text.Id)).ToList();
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

    private static string Validate(string name) => ItemName.Validate(name, MaxNameLength);

    private static void RequireNotDefault(Project project)
    {
        if (project.IsDefault)
        {
            throw new AppException(
                ErrorKind.Conflict, "default_project", "The default project cannot be renamed or deleted.");
        }
    }
}
