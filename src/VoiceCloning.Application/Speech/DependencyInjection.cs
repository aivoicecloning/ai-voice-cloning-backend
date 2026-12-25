using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Application.Speech;

internal static class SpeechDependencyInjection
{
    public static IServiceCollection AddSpeechModule(this IServiceCollection services) =>
        services
            .AddScoped<ISpeechTextValidator, SpeechTextValidator>()
            .AddScoped<ISpeechCapacityPolicy, SpeechCapacityPolicy>()
            .AddScoped<IRecordingQueries, RecordingQueries>()
            .AddScoped<RecordingManagement>()
            .AddScoped<IRecordingManagement>(sp => sp.GetRequiredService<RecordingManagement>())
            .AddScoped<IProjectRecordings>(sp => sp.GetRequiredService<RecordingManagement>())
            .AddScoped<IRecordingCleanup>(sp => sp.GetRequiredService<RecordingManagement>())
            .AddScoped<ISpeechJobFactory, SpeechJobFactory>()
            .AddScoped<SpeechOrdering>()
            .AddScoped<ISpeechOrdering>(sp => sp.GetRequiredService<SpeechOrdering>())
            .AddScoped<ISpeechSubmission>(sp => sp.GetRequiredService<SpeechOrdering>())
            .AddScoped<IProjectLookup, ProjectLookup>()
            .AddScoped<IProjectTextService, ProjectTextService>()
            .AddScoped<IProjectVoiceOrdering, ProjectVoiceOrdering>()
            .AddScoped<ProjectService>()
            .AddScoped<IProjectService>(sp => sp.GetRequiredService<ProjectService>())
            .AddScoped<IProjectCleanup>(sp => sp.GetRequiredService<ProjectService>())
            .AddScoped<ISpeechJobPublisher, SpeechJobPublisher>()
            .AddScoped<ISpeechFailureHandler, SpeechFailureHandler>()
            .AddScoped<ISpeechJobProcessor, SpeechJobProcessor>()
            .AddScoped<ISpeechJobRecovery, SpeechJobRecovery>();
}
