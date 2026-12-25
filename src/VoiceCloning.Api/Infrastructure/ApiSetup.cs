using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Api.Infrastructure;

internal static class Policies
{
    public const string Admin = "admin";
    public const string Read = "api-read";
    public const string Create = "api-create";
    public const string Library = "api-library";
    public const string Manage = "api-manage";

    /// <summary>For stopping work: either the creator of new work or a library manager may do it.</summary>
    public const string Control = "api-control";

    /// <summary>Limits what costs us money, disk space or processor time: new guests, uploads and new recordings.</summary>
    public const string Expensive = "expensive";
    public const string Analytics = "analytics";
}

public static class ApiSetup
{
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers().AddJsonOptions(json =>
            json.JsonSerializerOptions.Converters.Add(
                new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
        services.AddOpenApi();
        services.AddProblemDetails();
        services.AddExceptionHandler<AppExceptionHandler>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddHealthChecks();
        services.AddDataProtection().PersistKeysToDbContext<AppDbContext>();

        // The API is reachable only through the reverse proxy, whose container address is not known in advance.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
        });

        return services.AddSession(configuration).AddLimits(configuration);
    }

    private static IServiceCollection AddSession(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthentication>(ApiKeyAuthentication.SchemeName, null)
            .AddCookie(cookie =>
            {
                cookie.Cookie.Name = "session";
                cookie.Cookie.HttpOnly = true;
                cookie.Cookie.SameSite = SameSiteMode.Lax;
                cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                cookie.ExpireTimeSpan = TimeSpan.FromDays(180);
                cookie.SlidingExpiration = true;
                cookie.Events.OnRedirectToLogin = context => SetStatus(context.Response, StatusCodes.Status401Unauthorized);
                cookie.Events.OnRedirectToAccessDenied =
                    context => SetStatus(context.Response, StatusCodes.Status403Forbidden);
            });

        services.Configure<AdminOptions>(configuration.GetSection(AdminOptions.Section));
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Read, policy => policy.AddAuthenticationSchemes(ApiKeyAuthentication.SchemeName)
                .RequireAuthenticatedUser())
            .AddPolicy(Policies.Create, policy => policy.AddAuthenticationSchemes(ApiKeyAuthentication.SchemeName)
                .RequireClaim(ApiKeyAuthentication.CreateClaim, "true"))
            .AddPolicy(Policies.Library, policy => policy.AddAuthenticationSchemes(ApiKeyAuthentication.SchemeName)
                .RequireClaim(Policies.Library, "true"))
            .AddPolicy(Policies.Manage, policy => policy.AddAuthenticationSchemes(ApiKeyAuthentication.SchemeName)
                .RequireClaim(Policies.Manage, "true"))
            .AddPolicy(Policies.Control, policy => policy.AddAuthenticationSchemes(ApiKeyAuthentication.SchemeName)
                .RequireAssertion(context =>
                    context.User.HasClaim(ApiKeyAuthentication.CreateClaim, "true")
                    || context.User.HasClaim(Policies.Manage, "true")))
            .AddPolicy(Policies.Admin, policy => policy.RequireAssertion(context =>
                context.Resource is HttpContext http
                && http.RequestServices.GetRequiredService<IOptions<AdminOptions>>().Value.IsAdmin(
                    context.User.FindFirstValue(ClaimTypes.Email))));
        return services;
    }

    private static IServiceCollection AddLimits(this IServiceCollection services, IConfiguration configuration)
    {
        if (configuration.GetConnectionString("Redis") is { Length: > 0 } redis)
        {
            services.AddSingleton<IConnectionMultiplexer>(_ => RedisWindowLimiter.Connect(redis));
        }

        return services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(Policies.Read, context => PerAddress(
                context, Policies.Read, configuration.GetValue("RateLimits:ApiPerMinute", 240)));
            limiter.AddPolicy(Policies.Expensive, context => PerAddress(
                context, Policies.Expensive, configuration.GetValue("RateLimits:ExpensivePerMinute", 20)));
            limiter.AddPolicy(Policies.Analytics, context => PerAddress(
                context, Policies.Analytics, configuration.GetValue("RateLimits:AnalyticsPerMinute", 120)));
        });
    }

    /// <summary>Counted in Redis for all copies of the API together, or in memory when there is no Redis.</summary>
    private static RateLimitPartition<string> PerAddress(HttpContext context, string policy, int permitsPerMinute)
    {
        var window = TimeSpan.FromMinutes(1);
        var address = ToLimitKey(context.Connection.RemoteIpAddress);
        if (context.RequestServices.GetService<IConnectionMultiplexer>() is { } redis)
        {
            var logger = context.RequestServices.GetRequiredService<ILogger<RedisWindowLimiter>>();
            return RateLimitPartition.Get(address, key => new RedisWindowLimiter(
                redis, $"limit:{policy}:{key}", permitsPerMinute, window, logger));
        }

        return RateLimitPartition.GetFixedWindowLimiter(
            address, _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerMinute, Window = window });
    }

    /// <summary>One IPv6 visitor owns a whole /64 network and could use a new address for every request.</summary>
    private static string ToLimitKey(IPAddress? address) => address switch
    {
        null => "unknown",
        { IsIPv4MappedToIPv6: true } => address.MapToIPv4().ToString(),
        { AddressFamily: AddressFamily.InterNetworkV6 } => Convert.ToHexString(address.GetAddressBytes(), 0, 8),
        _ => address.ToString(),
    };

    private static Task SetStatus(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }
}
