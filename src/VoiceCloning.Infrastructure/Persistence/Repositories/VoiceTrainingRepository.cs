using VoiceCloning.Application.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class VoiceTrainingRepository(AppDbContext db) : IVoiceTrainingRepository
{
    public async Task<IReadOnlyList<Guid>> ActiveVoiceIdsAsync(Guid userId, CancellationToken ct) =>
        await db.VoiceTrainings.Where(t => t.UserId == userId &&
            (t.Status == VoiceTrainingStatus.Queued || t.Status == VoiceTrainingStatus.Running))
            .Select(t => t.VoiceId).ToListAsync(ct);

    public Task<VoiceTraining?> FindLatestAsync(Guid voiceId, CancellationToken ct) => db.VoiceTrainings
        .Where(t => t.VoiceId == voiceId).OrderByDescending(t => t.CreatedAt).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<VoiceTraining>> ListAsync(Guid voiceId, CancellationToken ct) =>
        await db.VoiceTrainings.Where(t => t.VoiceId == voiceId).ToListAsync(ct);

    public async Task<IReadOnlyList<VoiceTraining>> ListUnfinishedAsync(CancellationToken ct) => await db.VoiceTrainings
        .Where(t => t.Status == VoiceTrainingStatus.Queued || t.Status == VoiceTrainingStatus.Running)
        .OrderBy(t => t.CreatedAt).ToListAsync(ct);

    public Task<int> CountAsync(Guid userId, DateTimeOffset since, CancellationToken ct) => db.VoiceTrainings.CountAsync(
        t => t.UserId == userId && t.CreatedAt >= since
            && t.Status != VoiceTrainingStatus.Failed && t.Status != VoiceTrainingStatus.Cancelled, ct);

    public async Task<bool> TryAddWithinQuotaAsync(
        VoiceTraining training, int limit, DateTimeOffset since, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM identity.users WHERE \"Id\" = {training.UserId} FOR UPDATE", ct);
        if (await db.VoiceTrainings.AnyAsync(t => t.VoiceId == training.VoiceId
            && (t.Status == VoiceTrainingStatus.Queued || t.Status == VoiceTrainingStatus.Running), ct))
        {
            throw new ConcurrentUpdateException();
        }

        var count = await db.VoiceTrainings.CountAsync(
            t => t.UserId == training.UserId && t.CreatedAt >= since
                && t.Status != VoiceTrainingStatus.Failed && t.Status != VoiceTrainingStatus.Cancelled, ct);
        if (count >= limit)
        {
            return false;
        }

        try
        {
            db.VoiceTrainings.Add(training);
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConcurrentUpdateException(exception);
        }

        await transaction.CommitAsync(ct);
        return true;
    }

    public void Remove(VoiceTraining training) => db.VoiceTrainings.Remove(training);
}
