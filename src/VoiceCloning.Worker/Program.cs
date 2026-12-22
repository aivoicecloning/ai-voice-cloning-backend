using VoiceCloning.Application;
using VoiceCloning.Infrastructure;
using VoiceCloning.Infrastructure.Messaging;
using VoiceCloning.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddHostedService<SpeechJobConsumer>()
    .AddHostedService<MaintenanceService>();

await builder.Build().RunAsync();
