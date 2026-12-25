using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Application.Identity;

internal static class IdentityDependencyInjection
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services) =>
        services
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
            .AddScoped<IApiKeyAllowance, ApiKeyAllowance>();
}
