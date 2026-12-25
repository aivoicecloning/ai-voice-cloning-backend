using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Application.Gateway;

internal static class GatewayDependencyInjection
{
    public static IServiceCollection AddGatewayModule(this IServiceCollection services) =>
        services
            .AddSingleton<ILanguageCatalog, LanguageCatalog>();
}
