using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Api.Controllers;

[Tags("Developer")]
public sealed class DeveloperTrainingController(
    ICurrentApiKey apiKeys, IVoiceTrainingService trainings)
    : DeveloperEndpoint(apiKeys)
{
    [HttpGet("voices/{id:guid}/training")]
    public async Task<VoiceTrainingStateResponse> Training(Guid id, CancellationToken ct)
    {
        var state = await trainings.GetAsync(id, Owner, isUnlimited: false, ct);
        return VoiceTrainingStateResponse.From(state);
    }

    [HttpPost("voices/{id:guid}/training")]
    [Authorize(Policy = Policies.Create)]
    [RequestSizeLimit(UploadLimits.TrainingRequest)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimits.Training)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> StartTraining(Guid id, [FromForm] TrainVoiceRequest request, CancellationToken ct)
    {
        await using var recording = request.Recording.OpenReadStream();
        var training = await trainings.StartAsync(
            id, Owner, recording, request.ConsentConfirmed, isUnlimited: false, ct);
        return AcceptedAtAction(nameof(Training), new { id }, VoiceTrainingResponse.From(training));
    }

    [HttpDelete("voices/{id:guid}/training")]
    [Authorize(Policy = Policies.Control)]
    public async Task<NoContentResult> CancelTraining(Guid id, CancellationToken ct)
    {
        await trainings.CancelAsync(id, Owner, ct);
        return NoContent();
    }
}
