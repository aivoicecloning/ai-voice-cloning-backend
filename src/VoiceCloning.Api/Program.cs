using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application;
using VoiceCloning.Infrastructure;
using VoiceCloning.Infrastructure.Persistence;
using VoiceCloning.Infrastructure.Presets;

var builder = WebApplication.CreateBuilder(args);
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddApi(builder.Configuration);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseMiddleware<UsageSourceMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHealthChecks("/health");
app.MapControllers();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<SessionKeyImporter>().ImportAsync(
        app.Configuration["DataProtection:KeysDirectory"] ?? "data/keys", CancellationToken.None);
    await scope.ServiceProvider.GetRequiredService<PresetVoiceSeeder>().SeedAsync(CancellationToken.None);
}

// Connects now: a connection opened by the first requests would block all of them.
app.Services.GetService<IConnectionMultiplexer>();

await app.RunAsync();

public partial class Program;
