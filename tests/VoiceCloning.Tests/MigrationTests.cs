using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

public sealed class MigrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18.6-alpine3.24").Build();

    public Task InitializeAsync() => _database.StartAsync();

    public Task DisposeAsync() => _database.DisposeAsync().AsTask();

    [Fact]
    public async Task Old_recordings_move_to_the_default_project_of_their_owner_and_get_a_text()
    {
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_database.GetConnectionString()).Options);
        await db.GetService<IMigrator>().MigrateAsync("Initial");
        Guid[] owners = [Guid.NewGuid(), Guid.NewGuid()];
        foreach (var owner in (Guid[])[owners[0], owners[0], owners[1]])
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO speech.jobs ("Id", "UserId", "VoiceId", "VoiceName", "Text", "Language", "Translate",
                    "AllowExternal", "Cost", "Status", "Attempts", "UsedFallback", "CreatedAt", "UpdatedAt")
                VALUES (gen_random_uuid(), {owner}, gen_random_uuid(), 'Voice', 'Text', 'en', FALSE,
                    FALSE, 4, 'Completed', 1, FALSE, now(), now())
                """);
        }

        await db.Database.MigrateAsync();

        var projects = await db.Projects.ToListAsync();
        Assert.Equal(owners.Order(), projects.Select(p => p.UserId).Order());
        Assert.All(projects, p => Assert.True(p.IsDefault));
        var jobs = await db.SpeechJobs.ToListAsync();
        Assert.Equal(3, jobs.Count);
        Assert.All(jobs, j => Assert.Equal(projects.Single(p => p.UserId == j.UserId).Id, j.ProjectId));
        // Two recordings of the first owner have the same words.
        var texts = await db.ProjectTexts.ToListAsync();
        Assert.Equal(2, texts.Count);
        Assert.All(texts, t => Assert.NotNull(t.VoicedAt));
        Assert.Equal([1, 1, 2], jobs.Select(j => j.Number).Order());
        Assert.All(jobs, j => Assert.Equal(j.ProjectId, texts.Single(t => t.Id == j.TextId).ProjectId));
    }
}
