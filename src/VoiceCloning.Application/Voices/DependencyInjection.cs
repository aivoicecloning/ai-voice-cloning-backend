using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Application.Voices;

internal static class VoicesDependencyInjection
{
    public static IServiceCollection AddVoicesModule(this IServiceCollection services) =>
        services
            .AddScoped<IVoiceReader, VoiceReader>()
            .AddScoped<IVoiceOwnership, VoiceOwnership>()
            .AddScoped<IVoiceCreator, VoiceCreator>()
            .AddScoped<VoiceDeletion>()
            .AddScoped<IVoiceDeletion>(sp => sp.GetRequiredService<VoiceDeletion>())
            .AddScoped<IVoiceCleanup>(sp => sp.GetRequiredService<VoiceDeletion>())
            .AddScoped<ITrainingAccessReader, TrainingAccessReader>()
            .AddScoped<IVoiceTrainingService, VoiceTrainingService>()
            .AddScoped<ITrainingCleanup, TrainingCleanup>()
            .AddScoped<IVoiceTrainingPass, VoiceTrainingPass>();
}
