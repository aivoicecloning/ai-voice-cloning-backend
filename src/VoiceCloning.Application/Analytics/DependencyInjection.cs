using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Application.Analytics;

internal static class AnalyticsDependencyInjection
{
    public static IServiceCollection AddAnalyticsModule(this IServiceCollection services) =>
        services
            .AddScoped<IAnalyticsCleanup>(sp => sp.GetRequiredService<IAnalyticsRepository>())
            .AddScoped<AnalyticsService>()
            .AddScoped<IAnalyticsTracker>(sp => sp.GetRequiredService<AnalyticsService>())
            .AddScoped<IAnalyticsQueries>(sp => sp.GetRequiredService<AnalyticsService>());
}
