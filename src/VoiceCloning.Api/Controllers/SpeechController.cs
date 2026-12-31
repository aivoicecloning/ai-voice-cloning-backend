using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/speech")]
public sealed class SpeechController(
    IRecordingQueries speech, IRecordingManagement management, ICurrentUser currentUser) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> Create(
        CreateSpeechRequest request, [FromServices] ISpeechOrdering ordering, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        var job = await ordering.CreateAsync(
            user.Id, new CreateSpeechCommand(
                request.VoiceId, request.Text, request.Language, request.AllowExternal ?? user.AllowsExternal, request.ProjectId,
                request.TextId, request.Seed), ct);
        return AcceptedAtAction(nameof(Get), new { id = job.Id }, SpeechResponse.From(job));
    }

    /// <summary>Returns the recordings of a text, of a project or, without both, of the default project.</summary>
    /// <param name="search">Part of the name, of the text, of its translation or of the name of the voice, in any letter case.</param>
    /// <param name="ids">Only these recordings, from any project. For following the ones that are being made.</param>
    [HttpGet]
    public async Task<Page<SpeechResponse>> List(
        CancellationToken ct, Guid? projectId = null, Guid? textId = null, string? search = null, int skip = 0,
        int take = 20, [FromQuery] Guid[]? ids = null)
    {
        if (currentUser.Id is not { } userId)
        {
            return new Page<SpeechResponse>([], 0);
        }

        var page = ids is { Length: > 0 }
            ? await speech.ListAsync(userId, ids, ct)
            : await speech.ListAsync(userId, projectId, textId, search, skip, take, ct);
        return new Page<SpeechResponse>([.. page.Items.Select(SpeechResponse.From)], page.Total);
    }

    [HttpGet("{id:guid}")]
    public async Task<SpeechResponse> Get(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        return SpeechResponse.From(await speech.GetAsync(id, user.Id, ct));
    }

    [HttpGet("{id:guid}/audio")]
    [KeepAudio]
    public async Task<FileStreamResult> Audio(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        var (content, contentType) = await speech.OpenAudioAsync(id, user.Id, ct);
        return File(content, contentType, lastModified: null, KeepAudioAttribute.TagOf(id), enableRangeProcessing: true);
    }

    [HttpPut("{id:guid}/name")]
    public async Task<SpeechResponse> Rename(Guid id, NameRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        return SpeechResponse.From(await management.RenameAsync(id, user.Id, request.Name, ct));
    }

    [HttpDelete("{id:guid}")]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        await management.DeleteAsync(id, user.Id, ct);
        return NoContent();
    }
}
