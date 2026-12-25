using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application;
using VoiceCloning.Infrastructure.Persistence;
using VoiceCloning.Infrastructure;
using VoiceCloning.Worker;

namespace VoiceCloning.Tests.Architecture;

public sealed class DependencyInjectionTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Hosts_resolve_their_entry_points_and_scoped_services(bool api, bool gateways)
    {
        IHostApplicationBuilder builder = api
            ? WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = typeof(ApiSetup).Assembly.GetName().Name })
            : Host.CreateApplicationBuilder();
        builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        }));
        var config = builder.Configuration;
        config.Sources.Clear();
        config.AddInMemoryCollection();
        config["ConnectionStrings:Database"] = "Host=localhost;Database=composition";
        if (gateways)
        {
            config["VoiceGateway:BaseUrl"] = "https://example.invalid/";
            config["PaymentGateway:BaseUrl"] = "https://example.invalid/";
            config["PaymentGateway:ApiKey"] = "test";
            config["PaymentGateway:SigningSecret"] = "test";
        }

        var services = builder.Services.AddApplication().AddInfrastructure(config);
        if (api) services.AddApi(config);
        else services.AddWorker();

        IHost host = builder is WebApplicationBuilder web ? web.Build() : ((HostApplicationBuilder)builder).Build();
        await using var lifetime = (IAsyncDisposable)host;
        await using var scope = host.Services.CreateAsyncScope();
        await using var other = host.Services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        foreach (var registration in services.Where(s => s.ServiceType.Assembly == typeof(IUnitOfWork).Assembly))
        {
            provider.GetRequiredService(registration.ServiceType);
        }

        Assert.Same(provider.GetRequiredService<AppDbContext>(), provider.GetRequiredService<IUnitOfWork>());
        Assert.NotSame(provider.GetRequiredService<IUnitOfWork>(), other.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.Same(provider.GetRequiredService<ILanguageCatalog>(), other.ServiceProvider.GetRequiredService<ILanguageCatalog>());
        Assert.Equal(gateways, provider.GetRequiredService<ITrainingGateway>().IsEnabled);
        var key = provider.GetRequiredService<ICurrentApiKey>();
        Assert.Same(key, provider.GetRequiredService<IApiKeyContextWriter>());
        Assert.NotSame(key, other.ServiceProvider.GetRequiredService<ICurrentApiKey>());
        if (api)
        {
            var controllers = typeof(ApiSetup).Assembly.GetTypes().Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(ControllerBase)));
            Assert.NotEmpty(controllers);
            foreach (var type in controllers)
            {
                ActivatorUtilities.CreateInstance(provider, type);
                foreach (var parameter in type.GetMethods().SelectMany(m => m.GetParameters())
                    .Where(p => p.IsDefined(typeof(FromServicesAttribute))))
                {
                    provider.GetRequiredService(parameter.ParameterType);
                }
            }
        }
        else
        {
            var workers = host.Services.GetServices<IHostedService>();
            Assert.Contains(workers, w => w.GetType().Assembly == typeof(Worker.DependencyInjection).Assembly);
            Assert.Contains(workers, w => w.GetType().Assembly == typeof(AppDbContext).Assembly);
        }
    }
}
