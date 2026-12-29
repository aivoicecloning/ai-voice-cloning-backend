using Microsoft.AspNetCore.Mvc.Filters;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Identity;

namespace VoiceCloning.Api.Infrastructure;

/// <summary>Keys stay when a plan is over, but stop working until there is a new one. Runs before the body is read.</summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class RequireApiPlanAttribute : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var services = context.HttpContext.RequestServices;
        var key = services.GetRequiredService<ICurrentApiKey>().Key
            ?? throw new InvalidOperationException("Missing authenticated API key.");
        await services.GetRequiredService<IPlanService>().RequireApiAsync(key.UserId, context.HttpContext.RequestAborted);
        await next();
    }
}
