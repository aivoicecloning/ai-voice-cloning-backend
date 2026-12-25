using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Speech;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class ProjectRepository(AppDbContext db)
    : IProjectRepository, IProjectTextRepository
{
    public Task<Project?> FindAsync(Guid id, Guid userId, CancellationToken ct) =>
        db.Projects.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId, ct);

    public async Task<Project> GetDefaultAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var defaults = db.Projects.Where(p => p.UserId == userId && p.IsDefault);
        if (await defaults.FirstOrDefaultAsync(ct) is { } existing)
        {
            return existing;
        }

        // Several first requests of a new user come at the same time, and only one of them may create the project.
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO speech.projects ("Id", "UserId", "Name", "IsDefault", "CreatedAt")
            VALUES ({Guid.CreateVersion7()}, {userId}, {Project.DefaultName}, TRUE, {now})
            ON CONFLICT ("UserId") WHERE "IsDefault" DO NOTHING
            """, ct);
        return await defaults.FirstAsync(ct);
    }

    /// <summary>PostgreSQL gives a row a new version with every change, so their sum changes too.</summary>
    public async Task<IReadOnlyList<ProjectInList>> ListAsync(Guid userId, CancellationToken ct) =>
        await db.Projects
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.IsDefault)
            .ThenByDescending(p => p.CreatedAt)
            .Select(p => new ProjectInList(
                p,
                db.ProjectTexts
                    .Where(t => t.ProjectId == p.Id)
                    .Sum(t => Convert.ToInt64(EF.Property<uint>(t, "Version").ToString()))
                + db.SpeechJobs
                    .Where(j => j.ProjectId == p.Id)
                    .Sum(j => Convert.ToInt64(EF.Property<uint>(j, "Version").ToString()))))
            .ToListAsync(ct);

    public Task<int> CountAsync(Guid userId, CancellationToken ct) => db.Projects.CountAsync(p => p.UserId == userId, ct);

    public void Add(Project project) => db.Projects.Add(project);

    public void Remove(Project project) => db.Projects.Remove(project);

    public Task DeleteAllAsync(Guid userId, CancellationToken ct) =>
        db.Projects.Where(p => p.UserId == userId).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<ProjectText>> ListTextsAsync(Guid projectId, CancellationToken ct) =>
        await db.ProjectTexts
            .Where(t => t.ProjectId == projectId)
            .OrderBy(t => t.CreatedAt)
            .ThenBy(t => t.Id)
            .ToListAsync(ct);

    public Task<ProjectText?> FindTextAsync(Guid projectId, Guid textId, CancellationToken ct) =>
        db.ProjectTexts.FirstOrDefaultAsync(t => t.Id == textId && t.ProjectId == projectId, ct);

    public Task<ProjectText?> FindTextAsync(Guid projectId, string text, CancellationToken ct) =>
        db.ProjectTexts
            .Where(t => t.ProjectId == projectId && t.Text == text)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(ct);

    public void AddText(ProjectText text) => db.ProjectTexts.Add(text);

    public void RemoveText(ProjectText text) => db.ProjectTexts.Remove(text);
}
