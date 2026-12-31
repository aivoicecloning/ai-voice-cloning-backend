using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Mono.Cecil;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Common;
using VoiceCloning.Application;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests.Architecture;

public sealed class BoundaryTests
{
    private static readonly Assembly ApplicationAssembly = typeof(IUnitOfWork).Assembly;
    private static readonly Assembly ApiAssembly = typeof(ApiSetup).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(AppDbContext).Assembly;

    private static Type[] Services() => new ServiceCollection().AddApplication()
        .Select(s => s.ImplementationType)
        .OfType<Type>()
        .Where(t => t.Assembly == ApplicationAssembly)
        .Distinct().ToArray();

    [Fact]
    public void Core_assemblies_only_reference_inner_layers()
    {
        var domain = typeof(SpeechJob).Assembly;
        Assert.Empty(ProjectReferences(domain));
        Assert.Equal([domain.GetName().Name], ProjectReferences(ApplicationAssembly));
        Assert.All(ProjectReferences(InfrastructureAssembly), name =>
            Assert.True(name == domain.GetName().Name || name == ApplicationAssembly.GetName().Name, name));

        static IEnumerable<string?> ProjectReferences(Assembly assembly) => assembly.GetReferencedAssemblies()
            .Select(a => a.Name).Where(n => n!.StartsWith("VoiceCloning.", StringComparison.Ordinal));
    }

    [Fact]
    public void Application_implementations_are_internal_and_consume_only_approved_contracts()
    {
        var services = Services();
        Assert.NotEmpty(services);
        foreach (var service in services)
        {
            Assert.False(service.IsVisible, service.FullName);
            Assert.Contains(service.GetInterfaces(), i => i.Assembly == ApplicationAssembly);
            foreach (var parameter in service.GetConstructors().SelectMany(c => c.GetParameters()))
            {
                var dependency = parameter.ParameterType;
                Assert.True(dependency == typeof(TimeProvider) || dependency.IsInterface, $"{service} -> {dependency}");
                Assert.NotEqual(typeof(IServiceProvider), dependency);
                Assert.NotEqual(typeof(IServiceScopeFactory), dependency);
                if (dependency.Assembly != ApplicationAssembly) continue;

                var source = service.Namespace!.Split('.')[2];
                var target = dependency.Namespace!.Split('.')[2];
                if (source == target || target == "Common") continue;
                var allowed = source switch
                {
                    "Identity" => target is "Analytics" or "Billing" or "Speech" or "Support" or "Voices",
                    "Speech" => target is "Analytics" or "Billing" or "Gateway" or "Identity" or "Voices",
                    "Voices" => target is "Analytics" or "Billing" or "Gateway" or "Identity",
                    _ => false,
                };
                Assert.True(allowed, $"{service} -> {dependency}");
                Assert.False(dependency.Name.EndsWith("Repository", StringComparison.Ordinal),
                    $"{service} reaches into the persistence of {target}");
            }
        }
    }

    [Fact]
    public void Controllers_consume_interfaces_in_constructors_and_actions()
    {
        foreach (var controller in ApiAssembly.GetTypes().Where(t => t.IsSubclassOf(typeof(ControllerBase))))
        {
            var constructor = controller.GetConstructors().SelectMany(c => c.GetParameters());
            var actions = controller.GetMethods().SelectMany(m => m.GetParameters())
                .Where(p => p.IsDefined(typeof(FromServicesAttribute)));
            foreach (var p in constructor.Concat(actions))
            {
                Assert.True(p.ParameterType.IsInterface && p.ParameterType.Assembly != InfrastructureAssembly,
                    $"{controller} -> {p.ParameterType}");
            }
        }
    }

    [Fact]
    public void Implementations_and_service_location_stay_in_composition_code()
    {
        var implementations = Services().Select(t => t.FullName).ToHashSet();
        Assembly[] layers = [ApplicationAssembly, ApiAssembly, InfrastructureAssembly, typeof(Worker.DependencyInjection).Assembly];
        foreach (var assembly in layers)
        {
            using var module = ModuleDefinition.ReadModule(assembly.Location);
            // Include the compiler-generated state machines holding the bodies of async methods.
            foreach (var type in module.GetTypes())
            {
                var owner = type;
                while (owner.DeclaringType != null) owner = owner.DeclaringType;
                if (owner.Name.EndsWith("DependencyInjection", StringComparison.Ordinal)) continue;
                var controller = owner.Namespace.StartsWith("VoiceCloning.Api.Controllers", StringComparison.Ordinal);
                var calls = type.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions)
                    .Select(i => i.Operand).OfType<MethodReference>();
                foreach (var call in calls)
                {
                    var target = call.DeclaringType;
                    Assert.False(owner.FullName != target.FullName && implementations.Contains(target.FullName), $"{owner} calls {call}");
                    if (controller)
                    {
                        Assert.False(target.Namespace.StartsWith("VoiceCloning.Infrastructure", StringComparison.Ordinal),
                            $"{owner} calls {call}");
                    }

                    if (target.FullName is "System.IServiceProvider"
                        or "Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions")
                    {
                        Assert.False(controller || assembly == ApplicationAssembly, $"{owner} calls {call}");
                        if (call is GenericInstanceMethod generic)
                        {
                            Assert.DoesNotContain(generic.GenericArguments, t => implementations.Contains(t.FullName));
                        }
                    }
                }
            }
        }
    }
}
