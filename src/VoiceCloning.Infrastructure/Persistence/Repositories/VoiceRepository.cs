using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class VoiceRepository(AppDbContext db) : IVoiceRepository
{
    public Task<Voice?> FindAsync(Guid id, CancellationToken ct) => db.Voices.FirstOrDefaultAsync(v => v.Id == id, ct);

    public async Task<IReadOnlyList<Voice>> ListAvailableAsync(Guid? userId, string? language, CancellationToken ct) =>
        await db.Voices
            .AsNoTracking()
            .Where(v => v.OwnerId == null || v.OwnerId == userId)
            .Where(v => language == null || v.Language == language)
            .OrderBy(v => v.OwnerId == null)
            .ThenByDescending(v => v.CreatedAt)
            .ThenBy(v => v.Name)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Voice>> ListOwnedAsync(Guid ownerId, CancellationToken ct) =>
        await db.Voices.Where(v => v.OwnerId == ownerId).ToListAsync(ct);

    public Task<int> CountOwnedAsync(Guid ownerId, CancellationToken ct) =>
        db.Voices.CountAsync(v => v.OwnerId == ownerId, ct);

    public void Add(Voice voice) => db.Voices.Add(voice);

    public void Remove(Voice voice) => db.Voices.Remove(voice);
}
