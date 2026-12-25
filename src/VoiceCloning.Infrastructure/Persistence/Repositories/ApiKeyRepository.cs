using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class ApiKeyRepository(AppDbContext db, TimeProvider clock) : IApiKeyRepository
{
    public async Task<IReadOnlyList<ApiKey>> ListAsync(Guid userId, CancellationToken ct) =>
        await db.ApiKeys.AsNoTracking().Where(k => k.UserId == userId).OrderByDescending(k => k.CreatedAt)
            .ToListAsync(ct);

    public async Task<bool> TryAddAsync(ApiKey key, int limit, CancellationToken ct)
    {
        // Keep the limit even when two API servers issue keys at the same time.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM identity.users WHERE \"Id\" = {key.UserId} FOR UPDATE", ct);
        if (await db.ApiKeys.CountAsync(k => k.UserId == key.UserId, ct) >= limit)
        {
            return false;
        }

        db.ApiKeys.Add(key);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<ApiKey?> FindAsync(string digest, CancellationToken ct)
    {
        var key = await db.ApiKeys.AsNoTracking().SingleOrDefaultAsync(k => k.Digest == digest, ct);
        var now = clock.GetUtcNow();
        if (key != null && (key.LastUsedAt == null || key.LastUsedAt < now.AddMinutes(-1)))
        {
            await db.ApiKeys.Where(k => k.Id == key.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(k => k.LastUsedAt, now), ct);
        }
        return key;
    }

    public Task<ApiKey?> FindByIdAsync(Guid id, CancellationToken ct) =>
        db.ApiKeys.AsNoTracking().SingleOrDefaultAsync(k => k.Id == id, ct);

    public async Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct) =>
        await db.ApiKeys.Where(k => k.UserId == userId && k.Id == id).ExecuteDeleteAsync(ct) == 1;
}
