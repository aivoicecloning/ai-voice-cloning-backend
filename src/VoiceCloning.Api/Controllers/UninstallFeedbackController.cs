using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Support;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/uninstall-feedback")]
public sealed class UninstallFeedbackController(IUninstallFeedbackService feedback) : ControllerBase
{
    /// <summary>Open to everyone: the browser opens the page after the extension and its session are gone.</summary>
    [HttpPost]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<NoContentResult> Send(UninstallFeedbackRequest request, CancellationToken ct)
    {
        await feedback.SendAsync(request.Text, request.Locale, ct);
        return NoContent();
    }

    [HttpGet]
    [Authorize(Policies.Admin)]
    public async Task<IEnumerable<UninstallFeedbackResponse>> List(CancellationToken ct) =>
        (await feedback.ListAsync(ct)).Select(f => new UninstallFeedbackResponse(f.Id, f.Text, f.Locale, f.CreatedAt));
}
