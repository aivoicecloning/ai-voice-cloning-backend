using VoiceCloning.Application;
using VoiceCloning.Infrastructure;
using VoiceCloning.Infrastructure.Messaging;
using VoiceCloning.Infrastructure.Persistence;
using VoiceCloning.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddHostedService<SpeechJobConsumer>()
    .AddHostedService<MaintenanceService>();

var host = builder.Build();
await host.Services.WaitForMigrationsAsync();
await host.RunAsync();
