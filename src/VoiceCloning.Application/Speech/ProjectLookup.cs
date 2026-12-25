using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface IProjectLookup
{
    Task<Project> GetAsync(Guid id, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<ProjectText>> GetTextsAsync(Guid id, Guid userId, CancellationToken ct);
    Task<IReadOnlyList<ProjectText>> FindTextsAsync(
        Guid id, Guid userId, IReadOnlyList<Guid> textIds, CancellationToken ct);
}

internal sealed class ProjectLookup(
    IProjectRepository projects, IProjectTextRepository texts, IOptions<SpeechOptions> options) : IProjectLookup
{
    public async Task<Project> GetAsync(Guid id, Guid userId, CancellationToken ct) =>
        await projects.FindAsync(id, userId, ct) ?? throw AppException.NotFound("Project");

    public async Task<IReadOnlyList<ProjectText>> GetTextsAsync(Guid id, Guid userId, CancellationToken ct) =>
        await texts.ListTextsAsync((await GetAsync(id, userId, ct)).Id, ct);

    /// <summary>Returns the texts in the order they were added.</summary>
    public async Task<IReadOnlyList<ProjectText>> FindTextsAsync(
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
}
