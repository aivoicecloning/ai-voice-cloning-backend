using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    private static readonly Expression<Func<User, bool>> IsGuest = u => u.GoogleSubject == null && u.TelegramId == null;

    public Task<User?> FindAsync(Guid id, CancellationToken ct) => db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> FindByGoogleSubjectAsync(string subject, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.GoogleSubject == subject, ct);

    public Task<User?> FindByTelegramIdAsync(long telegramId, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.TelegramId == telegramId, ct);

    public async Task<IReadOnlyList<Guid>> FindGuestsCreatedBeforeAsync(
        DateTimeOffset moment, int limit, CancellationToken ct) =>
        await db.Users
            .Where(IsGuest)
            .Where(u => u.CreatedAt < moment)
            .OrderBy(u => u.CreatedAt)
            .Select(u => u.Id)
            .Take(limit)
            .ToListAsync(ct);

    public Task<bool> IsGuestAsync(Guid id, CancellationToken ct) =>
        db.Users.Where(IsGuest).AnyAsync(u => u.Id == id, ct);

    public void Add(User user) => db.Users.Add(user);

    public Task DeleteAsync(Guid id, CancellationToken ct) => db.Users.Where(u => u.Id == id).ExecuteDeleteAsync(ct);
}
