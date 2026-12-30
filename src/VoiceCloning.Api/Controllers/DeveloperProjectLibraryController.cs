using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Api.Controllers;

[Tags("DeveloperLibrary")]
public sealed class DeveloperProjectLibraryController(
    ICurrentApiKey apiKeys, IProjectTextService projectTexts)
    : DeveloperEndpoint(apiKeys)
{
    [HttpGet("projects/{id:guid}/texts")]
    [Authorize(Policy = Policies.Library)]
    public async Task<IEnumerable<TextWithRecordingsResponse>> Texts(Guid id, CancellationToken ct, bool all = true)
    {
        var texts = all
            ? await projectTexts.ListTextsAsync(id, Owner, ct)
            : await projectTexts.ListWaitingTextsAsync(id, Owner, ct);
        return texts.Select(TextWithRecordingsResponse.From);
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
    public async Task<IEnumerable<SpeechResponse>> VoiceTexts(
        Guid id, VoiceTextsRequest request, [FromServices] IProjectVoiceOrdering ordering,
        [FromServices] ICurrentUser currentUser, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        // The permission belongs to the account, an order with a key cannot give it.
        var command = new VoiceTextsCommand(
            request.TextIds, request.VoiceId, request.Language, user.AllowsExternal, request.Again);
        return (await ordering.VoiceTextsAsync(id, Owner, command, ct)).Select(SpeechResponse.From);
    }
}
