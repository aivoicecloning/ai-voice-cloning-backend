using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Support;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/support")]
public sealed class SupportController(SupportService support, ICurrentUser currentUser) : ControllerBase
{
    private const long MaxUploadBytes = (SupportService.MaxImages * SupportService.MaxImageBytes) + (1024 * 1024);

    [HttpPost]
    [RequestSizeLimit(MaxUploadBytes)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<NoContentResult> Send([FromForm] SupportRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        var images = (request.Images ?? []).Select(image => image.OpenReadStream()).ToList();
        await support.SendAsync(user, new NewSupportMessage(request.Subject, request.Message, request.Email, images), ct);
        return NoContent();
    }

    [HttpGet]
    [Authorize(Policies.Admin)]
    public async Task<IEnumerable<SupportMessageResponse>> List(CancellationToken ct) =>
        (await support.ListAsync(ct)).Select(m => new SupportMessageResponse(m.Id, m.Email, m.Subject, m.Text, m.ImageKeys.Length, m.CreatedAt));

    [HttpGet("{id:guid}/images/{index:int}")]
    [Authorize(Policies.Admin)]
    public async Task<FileStreamResult> Image(Guid id, int index, CancellationToken ct)
    {
        var (content, type) = await support.OpenImageAsync(id, index, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, type);
    }
}
