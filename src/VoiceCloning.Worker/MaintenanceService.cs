using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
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
        RepeatAsync<ISpeechJobRecovery>(TimeSpan.FromSeconds(15), stoppingToken),
        RepeatAsync<IVoiceTrainingPass>(TimeSpan.FromSeconds(15), stoppingToken),
        RepeatAsync<IWebhookDeliveryPass>(TimeSpan.FromSeconds(15), stoppingToken),
        RepeatAsync<IGuestRetention>(TimeSpan.FromHours(1), stoppingToken),
        RepeatAsync<IPurchaseNotifier>(TimeSpan.FromMinutes(1), stoppingToken),
        RepeatAsync<ISupportNotifier>(TimeSpan.FromMinutes(1), stoppingToken));

    private async Task RepeatAsync<TPass>(
        TimeSpan period, CancellationToken ct) where TPass : IBackgroundPass
    {
        using var timer = new PeriodicTimer(period);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<TPass>().RunAsync(ct);
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogError(exception, "{Pass} failed", typeof(TPass).Name);
            }
        }
    }
}
