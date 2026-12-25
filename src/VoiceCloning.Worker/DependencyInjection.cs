using VoiceCloning.Infrastructure.Messaging;

namespace VoiceCloning.Worker;

public static class DependencyInjection
{
    public static IServiceCollection AddWorker(this IServiceCollection services) =>
        services.AddHostedService<SpeechJobConsumer>().AddHostedService<MaintenanceService>();
}
