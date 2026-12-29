using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Support;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class UninstallFeedbackRepository(AppDbContext db) : IUninstallFeedbackRepository
{
    public void Add(UninstallFeedback feedback) => db.UninstallFeedback.Add(feedback);

    public async Task<IReadOnlyList<UninstallFeedback>> ListNewestAsync(int count, CancellationToken ct) =>
        await db.UninstallFeedback.AsNoTracking().OrderByDescending(f => f.CreatedAt).Take(count).ToListAsync(ct);
}
