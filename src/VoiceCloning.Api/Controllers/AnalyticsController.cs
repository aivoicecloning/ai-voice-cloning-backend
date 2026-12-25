using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Analytics;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/analytics")]
public sealed class AnalyticsController(IAnalyticsTracker tracker, IAnalyticsQueries analytics, ICurrentUser currentUser) : ControllerBase
{
    [HttpPost("events")]
    [EnableRateLimiting(Policies.Analytics)]
    public async Task<NoContentResult> Track(TrackEventRequest request, CancellationToken ct)
    {
        await tracker.TrackAsync(
            new TrackEventCommand(
                request.Name, request.Path, request.Locale, request.Referrer, request.VisitorId, currentUser.Id,
                User.FindFirstValue(ClaimTypes.Email), ClientNetwork.IpAddress(HttpContext), ClientNetwork.Country(Request)), ct);
        return NoContent();
    }

    [HttpGet("summary")]
    [Authorize(Policies.Admin)]
    public Task<AnalyticsSummary> Summary(CancellationToken ct, int days = 30, DateOnly? from = null, DateOnly? to = null) =>
        analytics.SummarizeAsync(days, from, to, ct);

    [HttpGet("users")]
    [Authorize(Policies.Admin)]
    public Task<AnalyticsUsersSummary> Users(
        CancellationToken ct, int days = 30, DateOnly? from = null, DateOnly? to = null,
        string? user = null, string? ip = null, string? country = null, string? tool = null) =>
        analytics.SummarizeUsersAsync(days, from, to, new AnalyticsUsersFilter(user, ip, country, tool), ct);
}
