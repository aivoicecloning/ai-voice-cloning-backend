using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Api.Controllers;

/// <summary>
/// Library access is deliberately separate: a key that only generates speech does not automatically expose every
/// historical text and recording, and a key that may manage the library cannot spend tokens unless creation is enabled.
/// </summary>
[ApiController]
[Route("api/v1")]
[Authorize(Policy = Policies.Read)]
[EnableRateLimiting(Policies.Read)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DeveloperLibraryController(
    ICurrentUser currentUser, IProjectService projects, IProjectTextService projectTexts,
    IProjectVoiceOrdering ordering, IRecordingQueries speech, IRecordingManagement management, IVoiceManagement voices) : ControllerBase
{
    private Guid Owner => currentUser.Id!.Value;

    [HttpGet("speech")]
    [Authorize(Policy = Policies.Library)]
    public async Task<Page<SpeechResponse>> Recordings(
        CancellationToken ct, Guid? projectId = null, Guid? textId = null, string? search = null, int skip = 0,
        int take = 20)
    {
        var page = await speech.ListAsync(Owner, projectId, textId, search, skip, take, ct);
        return new Page<SpeechResponse>([.. page.Items.Select(SpeechResponse.From)], page.Total);
    }

    [HttpGet("projects/{id:guid}/texts")]
    [Authorize(Policy = Policies.Library)]
    public async Task<IEnumerable<TextWithRecordingsResponse>> Texts(Guid id, CancellationToken ct, bool all = true)
    {
        var texts = all
            ? await projectTexts.ListTextsAsync(id, Owner, ct)
            : await projectTexts.ListWaitingTextsAsync(id, Owner, ct);
        return texts.Select(TextWithRecordingsResponse.From);
    }

    [HttpPost("projects")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<ProjectResponse> CreateProject(NameRequest request, CancellationToken ct) =>
        ProjectResponse.From(await projects.CreateAsync(Owner, request.Name, ct));

    [HttpPut("projects/{id:guid}")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<ProjectResponse> RenameProject(Guid id, NameRequest request, CancellationToken ct) =>
        ProjectResponse.From(await projects.RenameAsync(id, Owner, request.Name, ct));

    [HttpDelete("projects/{id:guid}")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<NoContentResult> DeleteProject(Guid id, CancellationToken ct)
    {
        await projects.DeleteAsync(id, Owner, ct);
        return NoContent();
    }

    [HttpPost("projects/{id:guid}/texts")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<ProjectTextResponse> AddText(Guid id, TextRequest request, CancellationToken ct) =>
        ProjectTextResponse.From(await projectTexts.AddTextAsync(id, Owner, request.Text, ct));

    [HttpPut("projects/{id:guid}/texts/{textId:guid}")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<ProjectTextResponse> ChangeText(Guid id, Guid textId, TextRequest request, CancellationToken ct) =>
        ProjectTextResponse.From(await projectTexts.ChangeTextAsync(id, textId, Owner, request.Text, ct));

    [HttpPut("projects/{id:guid}/texts/{textId:guid}/name")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<ProjectTextResponse> RenameText(
        Guid id, Guid textId, NameRequest request, CancellationToken ct) =>
        ProjectTextResponse.From(await projectTexts.RenameTextAsync(id, textId, Owner, request.Name, ct));

    [HttpPost("projects/{id:guid}/texts/merge")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<ProjectTextResponse> MergeTexts(Guid id, MergeTextsRequest request, CancellationToken ct) =>
        ProjectTextResponse.From(await projectTexts.MergeTextsAsync(id, Owner, request.TextIds, ct));

    [HttpDelete("projects/{id:guid}/texts/{textId:guid}")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<NoContentResult> DeleteText(Guid id, Guid textId, CancellationToken ct)
    {
        await projectTexts.DeleteTextAsync(id, textId, Owner, ct);
        return NoContent();
    }

    /// <summary>Voicing texts spends tokens and reads the saved words, so it needs both permissions.</summary>
    [HttpPost("projects/{id:guid}/texts/voice")]
    [Authorize(Policy = Policies.Create)]
    [Authorize(Policy = Policies.Library)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<IEnumerable<SpeechResponse>> VoiceTexts(Guid id, VoiceTextsRequest request, CancellationToken ct)
    {
        var command = new VoiceTextsCommand(request.TextIds, request.VoiceId, request.Language, AllowExternal: false, request.Again);
        return (await ordering.VoiceTextsAsync(id, Owner, command, ct)).Select(SpeechResponse.From);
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
    public async Task<NoContentResult> DeleteVoice(Guid id, CancellationToken ct)
    {
        await voices.DeleteAsync(id, Owner, ct);
        return NoContent();
    }
}
