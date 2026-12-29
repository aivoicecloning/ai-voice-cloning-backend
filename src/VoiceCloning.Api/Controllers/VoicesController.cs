using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class VoicesController(IVoiceReader voices, ILanguageCatalog languages, ICurrentUser currentUser)
    : ControllerBase
{
    [HttpGet("languages")]
    [ResponseCache(Duration = 600)]
    public async Task<IReadOnlyList<string>> Languages(CancellationToken ct) => (await languages.GetAsync(ct)).Languages;

    [HttpGet("languages/translation")]
    [ResponseCache(Duration = 600)]
    public async Task<IReadOnlyList<string>> TranslationLanguages(CancellationToken ct) =>
        (await languages.GetAsync(ct)).Translations;

    [HttpGet("voices")]
    public async Task<IEnumerable<VoiceResponse>> List(string? language, CancellationToken ct) =>
        (await voices.ListAsync(currentUser.Id, language, ct)).Select(VoiceResponse.From);

    [HttpPost("voices")]
    [RequestSizeLimit(UploadLimits.VoiceSample)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<VoiceResponse> Create(
        [FromForm] CreateVoiceRequest request, [FromServices] IVoiceCreator creator, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await using var recording = request.Recording.OpenReadStream();
        var voice = await creator.CreateAsync(
            request.ToCommand(user.Id, recording), ct);
        return VoiceResponse.From(voice);
    }

    [HttpGet("voices/{id:guid}/sample")]
    [KeepAudio]
    public async Task<FileStreamResult> Sample(Guid id, CancellationToken ct)
    {
        var voice = await voices.GetAvailableAsync(id, currentUser.Id, ct);
        return File(
            await voices.OpenSampleAsync(voice, ct), "audio/wav", lastModified: null, KeepAudioAttribute.TagOf(id),
            enableRangeProcessing: true);
    }

    [HttpDelete("voices/{id:guid}")]
    public async Task<NoContentResult> Delete(Guid id, [FromServices] IVoiceDeletion deletion, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        await deletion.DeleteAsync(id, user.Id, ct);
        return NoContent();
    }
}
