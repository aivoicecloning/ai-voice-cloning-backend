using VoiceCloning.Application;
using VoiceCloning.Infrastructure;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Worker;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services
            .AddApplication()
            .AddInfrastructure(builder.Configuration)
            .AddWorker();

        var host = builder.Build();
        await host.Services.WaitForMigrationsAsync();
        await host.RunAsync();
    }
}
