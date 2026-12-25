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
            .AddScoped<AccountService>()
            .AddScoped<ApiKeyService>()
            .AddScoped<ApiKeyContext>()
            .AddScoped<WebhookService>()
            .AddScoped<WebhookDeliveryPass>()
            .AddScoped<UserDataEraser>()
            .AddScoped<GuestRetention>()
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
