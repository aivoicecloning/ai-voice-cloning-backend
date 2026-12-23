using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VoiceCloning.Infrastructure.Persistence;

public static class MigrationWaiter
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The API changes the database when it starts. A worker of the same version that is faster would fail on every job.
    /// </summary>
    public static async Task WaitForMigrationsAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();
        while ((await database.GetPendingMigrationsAsync(ct)).Any())
        {
            logger.LogInformation("Waiting until the API has updated the database");
            await Task.Delay(Pause, ct);
        }
    }
}
