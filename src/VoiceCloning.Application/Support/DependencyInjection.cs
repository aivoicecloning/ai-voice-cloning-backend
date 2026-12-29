using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Application.Support;

internal static class SupportDependencyInjection
{
    public static IServiceCollection AddSupportModule(this IServiceCollection services) =>
        services
            .AddScoped<ISupportNotifier, SupportNotifier>()
            .AddScoped<IUninstallFeedbackService, UninstallFeedbackService>()
            .AddScoped<SupportService>()
            .AddScoped<ISupportService>(sp => sp.GetRequiredService<SupportService>())
            .AddScoped<ISupportCleanup>(sp => sp.GetRequiredService<SupportService>());
}
