using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Analytics;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Support;
using VoiceCloning.Application.Voices;
using VoiceCloning.Infrastructure.Audio;
using VoiceCloning.Infrastructure.Gateway;
using VoiceCloning.Infrastructure.Identity;
using VoiceCloning.Infrastructure.Mail;
using VoiceCloning.Infrastructure.Messaging;
using VoiceCloning.Infrastructure.Payments;
using VoiceCloning.Infrastructure.Persistence;
using VoiceCloning.Infrastructure.Persistence.Repositories;
using VoiceCloning.Infrastructure.Presets;
using VoiceCloning.Infrastructure.Storage;

namespace VoiceCloning.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .Configure<VoiceOptions>(configuration.GetSection(VoiceOptions.Section))
            .Configure<SpeechOptions>(configuration.GetSection(SpeechOptions.Section))
            .Configure<BillingOptions>(configuration.GetSection(BillingOptions.Section))
            .Configure<RetentionOptions>(configuration.GetSection(RetentionOptions.Section))
            .Configure<StorageOptions>(configuration.GetSection(StorageOptions.Section))
            .Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.Section))
            .Configure<GoogleOptions>(configuration.GetSection(GoogleOptions.Section))
            .Configure<TelegramOptions>(configuration.GetSection(TelegramOptions.Section))
            .Configure<MailOptions>(configuration.GetSection(MailOptions.Section))
            .Configure<PresetOptions>(configuration.GetSection(PresetOptions.Section));

        services.AddHttpClient(GoogleTokenVerifier.ClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddHttpClient(TelegramTokenVerifier.ClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddHttpClient(WebhookSender.ClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("VoiceCloning-Webhook/1.0");
        }).ConfigurePrimaryHttpMessageHandler(WebhookSender.CreateHandler);

        return services
            .AddPersistence(configuration)
            .AddVoiceGateway(configuration)
            .AddFileStorage(configuration)
            .AddSingleton<ITrainingFiles, TrainingFiles>()
            .AddSingleton<IAudioNormalizer, FfmpegAudioNormalizer>()
            .AddSingleton<ISupportMailer, SmtpSupportMailer>()
            .AddSingleton<IPurchaseMailer, SmtpPurchaseMailer>()
            .AddSingleton<IWebhookSender, WebhookSender>()
            .AddSingleton<ISpeechQueue, RabbitMqSpeechQueue>()
            .AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>()
            .AddSingleton<ITelegramTokenVerifier, TelegramTokenVerifier>()
            .AddPayments(configuration);
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddDbContext<AppDbContext>(db => db.UseNpgsql(configuration.GetConnectionString("Database")))
            .AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AppDbContext>())
            .AddScoped<IUserRepository, UserRepository>()
            .AddScoped<IApiKeyRepository, ApiKeyRepository>()
            .AddScoped<IWebhookDeliveryRepository, WebhookDeliveryRepository>()
            .AddScoped<IVoiceRepository, VoiceRepository>()
            .AddScoped<IVoiceTrainingRepository, VoiceTrainingRepository>()
            .AddScoped<SpeechJobRepository>()
            .AddScoped<ISpeechJobRepository>(sp => sp.GetRequiredService<SpeechJobRepository>())
            .AddScoped<IRecordingRepository>(sp => sp.GetRequiredService<SpeechJobRepository>())
            .AddScoped<IRecordingMaintenanceRepository>(sp => sp.GetRequiredService<SpeechJobRepository>())
            .AddScoped<ISpeechDispatchRepository>(sp => sp.GetRequiredService<SpeechJobRepository>())
            .AddScoped<ISpeechHeartbeat, SpeechHeartbeatRepository>()
            .AddScoped<ProjectRepository>()
            .AddScoped<IProjectRepository>(sp => sp.GetRequiredService<ProjectRepository>())
            .AddScoped<IProjectTextRepository>(sp => sp.GetRequiredService<ProjectRepository>())
            .AddScoped<IWalletRepository, WalletRepository>()
            .AddScoped<ISubscriptionRepository, SubscriptionRepository>()
            .AddScoped<IPaymentOrderRepository, PaymentOrderRepository>()
            .AddScoped<ISupportRepository, SupportRepository>()
            .AddScoped<IUninstallFeedbackRepository, UninstallFeedbackRepository>()
            .AddScoped<IAnalyticsRepository, AnalyticsRepository>()
            .AddScoped<PresetVoiceSeeder>()
            .AddScoped<SessionKeyImporter>();

    private static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(StorageOptions.Section).Get<StorageOptions>() ?? new();
        return options.S3.Bucket.Length > 0
            ? services.AddSingleton<IFileStorage, S3FileStorage>()
            : services.AddSingleton<IFileStorage, LocalFileStorage>();
    }

    private static IServiceCollection AddPayments(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(PaymentGatewayOptions.Section);
        services.Configure<PaymentGatewayOptions>(section).AddMemoryCache()
            .AddSingleton<IPaymentNotificationReader, PaymentNotificationReader>();
        var options = section.Get<PaymentGatewayOptions>() ?? new();
        if (options.BaseUrl is null)
        {
            return services.AddSingleton<IPaymentProvider, TestPaymentProvider>();
        }

        options.Validate();
        services.AddHttpClient(GatewayPaymentProvider.ClientName, client =>
        {
            client.BaseAddress = options.BaseUrl;
            // The payment system may need ten seconds for a bill and is asked twice when it fails.
            client.Timeout = TimeSpan.FromSeconds(45);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        });
        return services.AddSingleton<IPaymentProvider, GatewayPaymentProvider>();
    }

    private static IServiceCollection AddVoiceGateway(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(VoiceGatewayOptions.Section).Get<VoiceGatewayOptions>() ?? new();
        if (options.BaseUrl is null)
        {
            return services.AddSingleton<StubVoiceGateway>()
                .AddSingleton<IGatewayCapabilities>(sp => sp.GetRequiredService<StubVoiceGateway>())
                .AddSingleton<IGatewayCapacity>(sp => sp.GetRequiredService<StubVoiceGateway>())
                .AddSingleton<ISpeechGateway>(sp => sp.GetRequiredService<StubVoiceGateway>())
                .AddSingleton<ITrainingGateway, DisabledTrainingGateway>();
        }

        services.AddHttpClient(HttpVoiceGateway.ClientName, client =>
        {
            client.BaseAddress = options.BaseUrl;
            client.Timeout = options.Timeout;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        });
        return services.AddSingleton<HttpVoiceGateway>()
            .AddSingleton<IGatewayCapabilities>(sp => sp.GetRequiredService<HttpVoiceGateway>())
            .AddSingleton<IGatewayCapacity>(sp => sp.GetRequiredService<HttpVoiceGateway>())
            .AddSingleton<ISpeechGateway>(sp => sp.GetRequiredService<HttpVoiceGateway>())
            .AddSingleton<ITrainingGateway>(sp => sp.GetRequiredService<HttpVoiceGateway>());
    }
}
