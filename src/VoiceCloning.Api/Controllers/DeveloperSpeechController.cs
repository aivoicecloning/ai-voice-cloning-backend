using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Api.Contracts;

namespace VoiceCloning.Api.Controllers;

[Tags("Developer")]
public sealed class DeveloperSpeechController(
    ICurrentApiKey apiKeys, IRecordingQueries speech)
    : DeveloperEndpoint(apiKeys)
{
    [HttpPost("speech")]
    [Authorize(Policy = Policies.Create)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> CreateSpeech(
        SpeechOrder order, [FromServices] ISpeechOrdering ordering, [FromServices] ICurrentUser currentUser,
        CancellationToken ct)
    {
        // The permission belongs to the account, an order with a key cannot give it.
        var user = await currentUser.GetAsync(ct);
        var job = await ordering.CreateAsync(Owner, new CreateSpeechCommand(
            order.VoiceId, order.Text, order.Language, user.AllowsExternal, order.ProjectId, order.TextId), ct);
        return AcceptedAtAction(nameof(Recording), new { id = job.Id }, RecordingInfo.From(job));
    }

    [HttpGet("speech/{id:guid}")]
    public async Task<RecordingInfo> Recording(Guid id, CancellationToken ct)
    {
        var job = await speech.GetAsync(id, Owner, ct);
        return RecordingInfo.From(job);
    }

    [HttpGet("speech/{id:guid}/audio")]
    public async Task<FileStreamResult> Audio(Guid id, CancellationToken ct)
    {
        var (stream, contentType) = await speech.OpenAudioAsync(id, Owner, ct);
        return File(stream, contentType, enableRangeProcessing: true);
    }
}
