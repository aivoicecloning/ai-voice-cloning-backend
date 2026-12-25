using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Support;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Worker;

/// <summary>Runs the periodic passes. A failed pass is logged and repeated on the next tick.</summary>
internal sealed class MaintenanceService(IServiceScopeFactory scopes, ILogger<MaintenanceService> logger)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(
        RepeatAsync<ISpeechJobRecovery>(TimeSpan.FromSeconds(15), (recovery, ct) => recovery.RunAsync(ct), stoppingToken),
        RepeatAsync<IVoiceTrainingPass>(TimeSpan.FromSeconds(15), (pass, ct) => pass.RunAsync(ct), stoppingToken),
        RepeatAsync<IWebhookDeliveryPass>(TimeSpan.FromSeconds(15), (pass, ct) => pass.RunAsync(ct), stoppingToken),
        RepeatAsync<IGuestRetention>(TimeSpan.FromHours(1), (retention, ct) => retention.RunAsync(ct), stoppingToken),
        RepeatAsync<SupportNotifier>(TimeSpan.FromMinutes(1), (notifier, ct) => notifier.RunAsync(ct), stoppingToken));

    private async Task RepeatAsync<TPass>(
        TimeSpan period, Func<TPass, CancellationToken, Task> run, CancellationToken ct) where TPass : notnull
    {
        using var timer = new PeriodicTimer(period);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await run(scope.ServiceProvider.GetRequiredService<TPass>(), ct);
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogError(exception, "{Pass} failed", typeof(TPass).Name);
            }
        }
    }
}
