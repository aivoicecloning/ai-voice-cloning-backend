using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/speech")]
public sealed class SpeechController(SpeechService speech, CurrentUser currentUser) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> Create(CreateSpeechRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        var job = await speech.CreateAsync(
            user.Id, new CreateSpeechCommand(
                request.VoiceId, request.Text, request.Language, request.AllowExternal, request.ProjectId), ct);
        return AcceptedAtAction(nameof(Get), new { id = job.Id }, SpeechResponse.From(job));
    }

    /// <summary>Without a project returns the recordings of the default one.</summary>
    [HttpGet]
    public async Task<Page<SpeechResponse>> List(CancellationToken ct, Guid? projectId = null, int skip = 0, int take = 20)
    {
        if (currentUser.Id is not { } userId)
        {
            return new Page<SpeechResponse>([], 0);
        }

        var page = await speech.ListAsync(userId, projectId, skip, take, ct);
        return new Page<SpeechResponse>([.. page.Items.Select(SpeechResponse.From)], page.Total);
    }

    [HttpGet("{id:guid}")]
    public async Task<SpeechResponse> Get(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        return SpeechResponse.From(await speech.GetAsync(id, user.Id, ct));
    }

    [HttpGet("{id:guid}/audio")]
    public async Task<FileStreamResult> Audio(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        var (content, contentType) = await speech.OpenAudioAsync(id, user.Id, ct);
        return File(content, contentType, enableRangeProcessing: true);
    }

    [HttpDelete("{id:guid}")]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        await speech.DeleteAsync(id, user.Id, ct);
        return NoContent();
    }
}
