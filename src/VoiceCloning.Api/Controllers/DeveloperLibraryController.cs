using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Api.Controllers;

[Tags("DeveloperLibrary")]
public sealed class DeveloperLibraryController(
    ICurrentApiKey apiKeys, IRecordingQueries speech, IRecordingManagement management)
    : DeveloperEndpoint(apiKeys)
{
    [HttpGet("speech")]
    [Authorize(Policy = Policies.Library)]
    public async Task<Page<SpeechResponse>> Recordings(
        CancellationToken ct, Guid? projectId = null, Guid? textId = null, string? search = null, int skip = 0,
        int take = 20)
    {
        var page = await speech.ListAsync(Owner, projectId, textId, search, skip, take, ct);
        return new Page<SpeechResponse>([.. page.Items.Select(SpeechResponse.From)], page.Total);
    }

    [HttpPut("speech/{id:guid}/name")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<SpeechResponse> RenameRecording(Guid id, NameRequest request, CancellationToken ct) =>
        SpeechResponse.From(await management.RenameAsync(id, Owner, request.Name, ct));

    [HttpDelete("speech/{id:guid}")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<NoContentResult> DeleteRecording(Guid id, CancellationToken ct)
    {
        await management.DeleteAsync(id, Owner, ct);
        return NoContent();
    }

    [HttpDelete("voices/{id:guid}")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<NoContentResult> DeleteVoice(Guid id, [FromServices] IVoiceDeletion voices, CancellationToken ct)
    {
        await voices.DeleteAsync(id, Owner, ct);
        return NoContent();
    }
}
