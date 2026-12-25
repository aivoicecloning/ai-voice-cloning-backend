using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class VoicesController(VoiceService voices, LanguageCatalog languages, ICurrentUser currentUser)
    : ControllerBase
{
    private const long MaxUploadBytes = 20 * 1024 * 1024;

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
    [RequestSizeLimit(MaxUploadBytes)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<VoiceResponse> Create([FromForm] CreateVoiceRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        await using var recording = request.Recording.OpenReadStream();
        var voice = await voices.CreateAsync(
            new CreateVoiceCommand(
                user.Id, request.Name, request.Language, recording, request.Transcript, request.ConsentConfirmed), ct);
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
    public async Task<NoContentResult> Delete(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        await voices.DeleteAsync(id, user.Id, ct);
        return NoContent();
    }
}
