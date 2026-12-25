using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Api.Controllers;

public sealed record SpeechOrder(Guid VoiceId, [Required] string Text, string? Language, Guid? ProjectId, Guid? TextId);
public sealed record RecordingInfo(Guid Id, SpeechJobStatus Status, string Language, int Cost, string? ErrorCode)
{
    public static RecordingInfo From(SpeechJob job) => new(job.Id, job.Status, job.Language, job.Cost, job.ErrorCode);
}

[Tags("Developer")]
public sealed class DeveloperSpeechController(
    ICurrentApiKey apiKeys, IRecordingQueries speech)
    : DeveloperEndpoint(apiKeys)
{
    [HttpPost("speech")]
    [Authorize(Policy = Policies.Create)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> CreateSpeech(
        SpeechOrder order, [FromServices] ISpeechOrdering ordering, CancellationToken ct)
    {
        var job = await ordering.CreateAsync(Owner, new CreateSpeechCommand(
            order.VoiceId, order.Text, order.Language, AllowExternal: false, order.ProjectId, order.TextId), ct);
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
