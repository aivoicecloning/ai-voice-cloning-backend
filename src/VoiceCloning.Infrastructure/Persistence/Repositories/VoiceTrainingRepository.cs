using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class VoiceTrainingRepository(AppDbContext db) : IVoiceTrainingRepository
{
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

    public void Add(VoiceTraining training) => db.VoiceTrainings.Add(training);

    public void Remove(VoiceTraining training) => db.VoiceTrainings.Remove(training);
}
