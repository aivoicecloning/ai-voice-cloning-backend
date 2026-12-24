using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Support;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class SupportRepository(AppDbContext db) : ISupportRepository
{
    public void Add(SupportMessage message) => db.SupportMessages.Add(message);

    public void Remove(SupportMessage message) => db.SupportMessages.Remove(message);

    public Task<SupportMessage?> FindAsync(Guid id, CancellationToken ct) =>
        db.SupportMessages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id, ct);

    public Task<int> CountSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct) =>
        db.SupportMessages.CountAsync(m => m.UserId == userId && m.CreatedAt > since, ct);

    public async Task<IReadOnlyList<SupportMessage>> ListOfAsync(Guid userId, CancellationToken ct) =>
        await db.SupportMessages.Where(m => m.UserId == userId).ToListAsync(ct);

    public async Task<IReadOnlyList<SupportMessage>> ListNewestAsync(int count, CancellationToken ct) =>
        await db.SupportMessages.AsNoTracking().OrderByDescending(m => m.CreatedAt).Take(count).ToListAsync(ct);

    public async Task<IReadOnlyList<SupportMessage>> ListUnannouncedAsync(int count, CancellationToken ct) =>
        await db.SupportMessages.Where(m => m.AnnouncedAt == null).OrderBy(m => m.CreatedAt).Take(count).ToListAsync(ct);
}
