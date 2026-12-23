using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/projects")]
public sealed class ProjectsController(ProjectService projects, CurrentUser currentUser) : ControllerBase
{
    /// <summary>Empty for visitors who have not signed in.</summary>
    [HttpGet]
    public async Task<IEnumerable<ProjectResponse>> List(CancellationToken ct) =>
        await currentUser.FindAsync(ct) is { IsGuest: false } user
            ? (await projects.ListAsync(user.Id, ct)).Select(ProjectResponse.From)
            : [];

    [HttpPost]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<ProjectResponse> Create(ProjectNameRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        return ProjectResponse.From(await projects.CreateAsync(user.Id, request.Name, ct));
    }

    [HttpPut("{id:guid}")]
    public async Task<ProjectResponse> Rename(Guid id, ProjectNameRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        return ProjectResponse.From(await projects.RenameAsync(id, user.Id, request.Name, ct));
    }

    [HttpDelete("{id:guid}")]
    public async Task<NoContentResult> Delete(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await projects.DeleteAsync(id, user.Id, ct);
        return NoContent();
    }

    /// <summary>Saves a text for later.</summary>
    [HttpPost("{id:guid}/texts")]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<ProjectTextResponse> AddText(Guid id, TextRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        return ProjectTextResponse.From(await projects.AddTextAsync(id, user.Id, request.Text, ct));
    }

    [HttpPut("{id:guid}/texts/{textId:guid}")]
    public async Task<ProjectTextResponse> ChangeText(
        Guid id, Guid textId, TextRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        return ProjectTextResponse.From(await projects.ChangeTextAsync(id, textId, user.Id, request.Text, ct));
    }

    [HttpPut("{id:guid}/texts/{textId:guid}/name")]
    public async Task<ProjectTextResponse> RenameText(
        Guid id, Guid textId, ProjectNameRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        return ProjectTextResponse.From(await projects.RenameTextAsync(id, textId, user.Id, request.Name, ct));
    }

    /// <summary>Joins several texts into one, in the order they were added. It keeps the recordings of all of them.</summary>
    [HttpPost("{id:guid}/texts/merge")]
    public async Task<ProjectTextResponse> MergeTexts(Guid id, MergeTextsRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        return ProjectTextResponse.From(await projects.MergeTextsAsync(id, user.Id, request.TextIds, ct));
    }

    /// <summary>Makes a recording of every text.</summary>
    [HttpPost("{id:guid}/texts/voice")]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<IEnumerable<SpeechResponse>> VoiceTexts(
        Guid id, VoiceTextsRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        var command = new VoiceTextsCommand(
            request.TextIds, request.VoiceId, request.Language, request.AllowExternal, request.Again);
        return (await projects.VoiceTextsAsync(id, user.Id, command, ct)).Select(SpeechResponse.From);
    }

    /// <summary>Returns the texts that wait to be voiced, or all of them.</summary>
    [HttpGet("{id:guid}/texts")]
    public async Task<IEnumerable<TextWithRecordingsResponse>> Texts(Guid id, CancellationToken ct, bool all = false)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        var texts = all
            ? await projects.ListTextsAsync(id, user.Id, ct)
            : await projects.ListWaitingTextsAsync(id, user.Id, ct);
        return texts.Select(TextWithRecordingsResponse.From);
    }

    [HttpDelete("{id:guid}/texts/{textId:guid}")]
    public async Task<NoContentResult> DeleteText(Guid id, Guid textId, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await projects.DeleteTextAsync(id, textId, user.Id, ct);
        return NoContent();
    }
}
