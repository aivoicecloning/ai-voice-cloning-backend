using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Application.Voices;

internal static class VoicesDependencyInjection
{
    public static IServiceCollection AddVoicesModule(this IServiceCollection services) =>
        services
            .AddScoped<IVoiceReader, VoiceReader>()
            .AddScoped<IVoiceOwnership, VoiceOwnership>()
            .AddScoped<VoiceService>()
            .AddScoped<IVoiceManagement>(sp => sp.GetRequiredService<VoiceService>())
            .AddScoped<IVoiceCleanup>(sp => sp.GetRequiredService<VoiceService>())
            .AddScoped<VoiceTrainingService>()
            .AddScoped<IVoiceTrainingService>(sp => sp.GetRequiredService<VoiceTrainingService>())
            .AddScoped<ITrainingCleanup>(sp => sp.GetRequiredService<VoiceTrainingService>())
            .AddScoped<IVoiceTrainingPass, VoiceTrainingPass>();
}
