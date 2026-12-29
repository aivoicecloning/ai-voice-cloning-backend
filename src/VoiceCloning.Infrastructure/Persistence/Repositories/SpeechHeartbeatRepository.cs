using Microsoft.EntityFrameworkCore;
using VoiceCloning.Application.Speech;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Infrastructure.Persistence.Repositories;

internal sealed class SpeechHeartbeatRepository(AppDbContext db) : ISpeechHeartbeat
{
    public Task MarkAliveAsync(IReadOnlyCollection<Guid> jobIds, DateTimeOffset now, CancellationToken ct)
    {
        var ids = jobIds.ToArray();
        var running = nameof(SpeechJobStatus.Running);
        return db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO speech.job_heartbeats ("JobId", "SeenAt")
            SELECT "Id", {now} FROM speech.jobs WHERE "Id" = ANY({ids}) AND "Status" = {running}
            ON CONFLICT ("JobId") DO UPDATE SET "SeenAt" = excluded."SeenAt"
            """, ct);
    }
}
