using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Controllers;

/// <summary>All v1 operations require a bearer key and a paid plan, including those with additional permissions.</summary>
[ApiController]
[Route("api/v1")]
[Authorize(Policy = Policies.Read)]
[RequireApiPlan]
[EnableRateLimiting(Policies.Read)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class DeveloperEndpoint(ICurrentApiKey apiKeys) : ControllerBase
{
    protected ApiKey Key => apiKeys.Key ?? throw new InvalidOperationException("Missing authenticated API key.");
    protected Guid Owner => Key.UserId;
}
