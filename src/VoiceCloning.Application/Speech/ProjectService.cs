using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface IProjectService
{
    Task<IReadOnlyList<ProjectInList>> ListAsync(Guid userId, CancellationToken ct);
    Task<Project> CreateAsync(Guid userId, string name, CancellationToken ct);
    Task<Project> RenameAsync(Guid id, Guid userId, string name, CancellationToken ct);
    Task DeleteAsync(Guid id, Guid userId, CancellationToken ct);
}

public interface IProjectCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}

internal sealed class ProjectService(
    IProjectRepository projects, IProjectLookup lookup, IProjectRecordings recordings,
    IPlanService plans, IUnitOfWork unitOfWork, TimeProvider clock) : IProjectService, IProjectCleanup
{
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
        var project = Project.Create(userId, ItemName.ValidateProjectName(name), clock.GetUtcNow());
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
        var project = await lookup.GetAsync(id, userId, ct);
        RequireNotDefault(project);
        project.Rename(ItemName.ValidateProjectName(name));
        await unitOfWork.SaveChangesAsync(ct);
        return project;
    }

    /// <summary>Deletes the project with all its texts and recordings.</summary>
    public async Task DeleteAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var project = await lookup.GetAsync(id, userId, ct);
        RequireNotDefault(project);
        await recordings.DeleteProjectAsync(project.Id, ct);
        projects.Remove(project);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>The recordings must be deleted before.</summary>
    public Task DeleteAllAsync(Guid userId, CancellationToken ct) => projects.DeleteAllAsync(userId, ct);

    private static void RequireNotDefault(Project project)
    {
        if (project.IsDefault)
        {
            throw new AppException(
                ErrorKind.Conflict, "default_project", "The default project cannot be renamed or deleted.");
        }
    }
}
