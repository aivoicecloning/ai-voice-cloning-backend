using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/voices/{id:guid}/training")]
public sealed class VoiceTrainingController(
    VoiceTrainingService trainings, CurrentUser currentUser, IOptions<AdminOptions> admins) : ControllerBase
{
    /// <summary>Cloudflare lets through 100 MB. That is 30 minutes of MP3 with a lot to spare.</summary>
    private const long MaxUploadBytes = 95 * 1024 * 1024;

    [HttpGet]
    public async Task<VoiceTrainingStateResponse> Get(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        var state = await trainings.GetAsync(id, user.Id, IsUnlimited(user), ct);
        return new VoiceTrainingStateResponse(
            state.IsAllowed, state.Latest is { } latest ? VoiceTrainingResponse.From(latest) : null);
    }

    [HttpPost]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> Start(Guid id, [FromForm] TrainVoiceRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await using var recording = request.Recording.OpenReadStream();
        var training = await trainings.StartAsync(
            id, user.Id, recording, request.ConsentConfirmed, IsUnlimited(user), ct);
        return AcceptedAtAction(nameof(Get), new { id }, VoiceTrainingResponse.From(training));
    }

    [HttpDelete]
    public async Task<NoContentResult> Cancel(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await trainings.CancelAsync(id, user.Id, ct);
        return NoContent();
    }

    private bool IsUnlimited(User user) => admins.Value.IsAdmin(user.Email);
}
