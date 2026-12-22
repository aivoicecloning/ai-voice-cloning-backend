using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace VoiceCloning.Api.Infrastructure;

internal static class Policies
{
    public const string Admin = "admin";

    /// <summary>Limits what costs us money, disk space or processor time: new guests, uploads and new recordings.</summary>
    public const string Expensive = "expensive";
    public const string Analytics = "analytics";
}

internal static class ApiSetup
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
        services.AddScoped<CurrentUser>();
        services.AddHealthChecks();
        services.AddDataProtection().PersistKeysToFileSystem(
            new DirectoryInfo(configuration["DataProtection:KeysDirectory"] ?? "data/keys"));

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
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(cookie =>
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
        services.AddAuthorizationBuilder().AddPolicy(Policies.Admin, policy => policy.RequireAssertion(context =>
            context.Resource is HttpContext http
            && http.RequestServices.GetRequiredService<IOptions<AdminOptions>>().Value.IsAdmin(
                context.User.FindFirstValue(ClaimTypes.Email))));
        return services;
    }

    private static IServiceCollection AddLimits(this IServiceCollection services, IConfiguration configuration) =>
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(Policies.Expensive, context => PerAddress(context, configuration.GetValue(
                "RateLimits:ExpensivePerMinute", 20)));
            limiter.AddPolicy(Policies.Analytics, context => PerAddress(context, configuration.GetValue(
                "RateLimits:AnalyticsPerMinute", 120)));
        });

    private static RateLimitPartition<string> PerAddress(HttpContext context, int permitsPerMinute) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ToLimitKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
            });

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
