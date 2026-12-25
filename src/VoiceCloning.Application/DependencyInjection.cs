using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Analytics;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Support;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services
            .AddSingleton(TimeProvider.System)
            .AddSingleton<ILanguageCatalog, LanguageCatalog>()
            .AddScoped<IAccountService, AccountService>()
            .AddScoped<ApiKeyService>()
            .AddScoped<IApiKeyService>(sp => sp.GetRequiredService<ApiKeyService>())
            .AddScoped<IApiKeyAuthenticator>(sp => sp.GetRequiredService<ApiKeyService>())
            .AddScoped<ApiKeyContext>()
            .AddScoped<ICurrentApiKey>(sp => sp.GetRequiredService<ApiKeyContext>())
            .AddScoped<IApiKeyContextWriter>(sp => sp.GetRequiredService<ApiKeyContext>())
            .AddScoped<IUserReader>(sp => sp.GetRequiredService<IUserRepository>())
            .AddScoped<IWebhookEventWriter, WebhookService>()
            .AddScoped<IWebhookDeliveryPass, WebhookDeliveryPass>()
            .AddScoped<IUserDataEraser, UserDataEraser>()
            .AddScoped<IGuestRetention, GuestRetention>()
            .AddScoped<ISupportNotifier, SupportNotifier>()
            .AddScoped<IVoiceReader, VoiceReader>()
            .AddScoped<IVoiceOwnership, VoiceOwnership>()
            .AddScoped<VoiceService>()
            .AddScoped<IVoiceManagement>(sp => sp.GetRequiredService<VoiceService>())
            .AddScoped<IVoiceCleanup>(sp => sp.GetRequiredService<VoiceService>())
            .AddScoped<VoiceTrainingService>()
            .AddScoped<IVoiceTrainingService>(sp => sp.GetRequiredService<VoiceTrainingService>())
            .AddScoped<ITrainingCleanup>(sp => sp.GetRequiredService<VoiceTrainingService>())
            .AddScoped<IVoiceTrainingPass, VoiceTrainingPass>()
            .AddScoped<IWalletCleanup>(sp => sp.GetRequiredService<IWalletRepository>())
            .AddScoped<WalletService>()
            .AddScoped<IWalletReader>(sp => sp.GetRequiredService<WalletService>())
            .AddScoped<ISignUpBonus>(sp => sp.GetRequiredService<WalletService>())
            .AddScoped<IPurchaseBilling>(sp => sp.GetRequiredService<WalletService>())
            .AddScoped<ISpeechBilling>(sp => sp.GetRequiredService<WalletService>())
            .AddScoped<SubscriptionService>()
            .AddScoped<ISubscriptionReader>(sp => sp.GetRequiredService<SubscriptionService>())
            .AddScoped<ISubscriptionCancellation>(sp => sp.GetRequiredService<SubscriptionService>())
            .AddScoped<ISubscriptionPayments>(sp => sp.GetRequiredService<SubscriptionService>())
            .AddScoped<IPlanService, PlanService>()
            .AddScoped<OrderService>()
            .AddScoped<IOrderService>(sp => sp.GetRequiredService<OrderService>())
            .AddScoped<IPaymentNotificationHandler>(sp => sp.GetRequiredService<OrderService>())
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
            .AddScoped<IApiKeyAllowance, ApiKeyAllowance>()
            .AddScoped<ProjectService>()
            .AddScoped<IProjectService>(sp => sp.GetRequiredService<ProjectService>())
            .AddScoped<IProjectCleanup>(sp => sp.GetRequiredService<ProjectService>())
            .AddScoped<ISpeechJobPublisher, SpeechJobPublisher>()
            .AddScoped<ISpeechFailureHandler, SpeechFailureHandler>()
            .AddScoped<ISpeechJobProcessor, SpeechJobProcessor>()
            .AddScoped<ISpeechJobRecovery, SpeechJobRecovery>()
            .AddScoped<SupportService>()
            .AddScoped<ISupportService>(sp => sp.GetRequiredService<SupportService>())
            .AddScoped<ISupportCleanup>(sp => sp.GetRequiredService<SupportService>())
            .AddScoped<IAnalyticsCleanup>(sp => sp.GetRequiredService<IAnalyticsRepository>())
            .AddScoped<AnalyticsService>()
            .AddScoped<IAnalyticsTracker>(sp => sp.GetRequiredService<AnalyticsService>())
            .AddScoped<IAnalyticsQueries>(sp => sp.GetRequiredService<AnalyticsService>());
}
