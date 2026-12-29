using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Speech;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class SpeechJobRepository(AppDbContext db)
    : ISpeechJobRepository, IRecordingRepository, IRecordingMaintenanceRepository, ISpeechDispatchRepository
{
    public Task<SpeechJob?> FindAsync(Guid id, CancellationToken ct) =>
        db.SpeechJobs.Include(j => j.Source).FirstOrDefaultAsync(j => j.Id == id, ct);

    public async Task<Page<SpeechJob>> ListAsync(
        Guid userId, Guid? projectId, Guid? textId, string? search, int skip, int take, CancellationToken ct)
    {
        var owned = db.SpeechJobs
            .AsNoTracking()
            .Where(j => j.UserId == userId)
            .Where(j => textId != null
                ? j.TextId == textId
                : db.Projects.Any(p => p.Id == j.ProjectId && (projectId == null ? p.IsDefault : p.Id == projectId)));
        if (!string.IsNullOrEmpty(search))
        {
            var words = search.ToLowerInvariant();
            owned = owned.Where(j => j.Text.ToLower().Contains(words)
                || (j.Name != null && j.Name.ToLower().Contains(words))
                || (j.Source!.Name != null && j.Source.Name.ToLower().Contains(words))
                || j.VoiceName.ToLower().Contains(words)
                || (j.TranslatedText != null && j.TranslatedText.ToLower().Contains(words)));
        }

        var items = await owned.Include(j => j.Source).OrderByDescending(j => j.CreatedAt).Skip(skip).Take(take).ToListAsync(ct);
        return new Page<SpeechJob>(items, await owned.CountAsync(ct));
    }

    public async Task<IReadOnlyList<SpeechJob>> ListAsync(
        Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.SpeechJobs
            .AsNoTracking()
            .Include(j => j.Source)
            .Where(j => j.UserId == userId && ids.Contains(j.Id))
            .OrderByDescending(j => j.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SpeechJob>> ListAllAsync(Guid userId, CancellationToken ct) =>
        await db.SpeechJobs.Where(j => j.UserId == userId).ToListAsync(ct);

    public async Task<IReadOnlyList<SpeechJob>> ListByProjectAsync(Guid projectId, CancellationToken ct) =>
        await db.SpeechJobs.Where(j => j.ProjectId == projectId).ToListAsync(ct);

    public async Task<IReadOnlyList<SpeechJob>> ListByTextsAsync(
        IReadOnlyCollection<Guid> textIds, CancellationToken ct) =>
        await db.SpeechJobs.Where(j => textIds.Contains(j.TextId)).ToListAsync(ct);

    public async Task<IReadOnlyList<SpeechJobSummary>> ListSummariesAsync(Guid projectId, CancellationToken ct) =>
        await db.SpeechJobs
            .Where(j => j.ProjectId == projectId)
            .OrderBy(j => j.CreatedAt)
            .Select(j => new SpeechJobSummary(j.Id, j.TextId, j.VoiceName, j.Language, j.Status, j.CreatedAt))
            .ToListAsync(ct);

    public async Task<int> GetNextNumberAsync(Guid textId, string language, CancellationToken ct) =>
        1 + (await db.SpeechJobs
            .Where(j => j.TextId == textId && j.Language == language)
            .MaxAsync(j => (int?)j.Number, ct) ?? 0);

    public Task<int> CountActiveAsync(Guid userId, CancellationToken ct) =>
        db.SpeechJobs.CountAsync(
            j => j.UserId == userId && (j.Status == SpeechJobStatus.Queued || j.Status == SpeechJobStatus.Running), ct);

    public async Task<IReadOnlyList<SpeechJob>> ListAbandonedAsync(
        DateTimeOffset silentSince, int limit, CancellationToken ct) =>
        await db.SpeechJobs
            .Where(j => j.Status == SpeechJobStatus.Running && j.UpdatedAt < silentSince)
            .Where(j => !db.SpeechHeartbeats.Any(h => h.JobId == j.Id && h.SeenAt >= silentSince))
            .OrderBy(j => j.UpdatedAt)
            .Take(limit)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SpeechJob>> ListUnpublishedAsync(
        DateTimeOffset updatedBefore, int limit, CancellationToken ct) =>
        await db.SpeechJobs
            .AsNoTracking()
            .Where(j => j.Status == SpeechJobStatus.Queued && j.PublishedAt == null && j.UpdatedAt < updatedBefore)
            .OrderBy(j => j.UpdatedAt)
            .Take(limit)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SpeechJob>> ListPublishedAsync(
        DateTimeOffset publishedBefore, int limit, CancellationToken ct) =>
        await db.SpeechJobs
            .AsNoTracking()
            .Where(j => j.Status == SpeechJobStatus.Queued && j.PublishedAt < publishedBefore)
            .OrderBy(j => j.PublishedAt)
            .Take(limit)
            .ToListAsync(ct);

    public async Task<bool> TryMarkPublishedAsync(SpeechJob job, DateTimeOffset now, CancellationToken ct) =>
        await db.SpeechJobs
            .Where(j => j.Id == job.Id && j.Status == SpeechJobStatus.Queued && j.PublishedAt == job.PublishedAt)
            .ExecuteUpdateAsync(set => set.SetProperty(j => j.PublishedAt, now), ct) > 0;

    public Task MarkUnpublishedAsync(Guid id, CancellationToken ct) =>
        db.SpeechJobs
            .Where(j => j.Id == id && j.Status == SpeechJobStatus.Queued)
            .ExecuteUpdateAsync(set => set.SetProperty(j => j.PublishedAt, (DateTimeOffset?)null), ct);

    public void Add(SpeechJob job) => db.SpeechJobs.Add(job);

    public void Remove(SpeechJob job) => db.SpeechJobs.Remove(job);
}
