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
            .AddSingleton<LanguageCatalog>()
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
            .AddScoped<SupportNotifier>()
            .AddScoped<VoiceService>()
            .AddScoped<VoiceTrainingService>()
            .AddScoped<VoiceTrainingPass>()
            .AddScoped<WalletService>()
            .AddScoped<SubscriptionService>()
            .AddScoped<PlanService>()
            .AddScoped<OrderService>()
            .AddScoped<SpeechService>()
            .AddScoped<ProjectService>()
            .AddScoped<SpeechJobPublisher>()
            .AddScoped<SpeechJobProcessor>()
            .AddScoped<SpeechJobRecovery>()
            .AddScoped<SupportService>()
            .AddScoped<AnalyticsService>();
}
