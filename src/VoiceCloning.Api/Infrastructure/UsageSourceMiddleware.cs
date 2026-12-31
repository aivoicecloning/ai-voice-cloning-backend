using VoiceCloning.Application.Analytics;

namespace VoiceCloning.Api.Infrastructure;

/// <summary>Tells the statistics which program sent the request.</summary>
internal sealed class UsageSourceMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context, IUsageSourceWriter source)
    {
        source.Set(GetSource(context.Request));
        return next(context);
    }

    private static string GetSource(HttpRequest request)
    {
        if (request.Path.StartsWithSegments("/api/v1")) return UsageSources.Api;
        return request.Headers.Origin.ToString().StartsWith("chrome-extension://", StringComparison.Ordinal)
            ? UsageSources.Extension
            : UsageSources.Site;
    }
}
