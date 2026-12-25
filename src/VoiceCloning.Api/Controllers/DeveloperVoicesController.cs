using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Api.Controllers;

[Tags("Developer")]
public sealed class DeveloperVoicesController(
    ICurrentApiKey apiKeys, ILanguageCatalog languages, IVoiceReader voices)
    : DeveloperEndpoint(apiKeys)
{
    [HttpGet("languages")]
    public Task<GatewayCapabilities> Languages(CancellationToken ct) => languages.GetAsync(ct);

    [HttpGet("voices")]
    public async Task<IEnumerable<VoiceResponse>> Voices(string? language, CancellationToken ct) =>
        (await voices.ListAsync(Owner, language, ct)).Select(VoiceResponse.From);

    [HttpPost("voices")]
    [Authorize(Policy = Policies.Create)]
    [RequestSizeLimit(UploadLimits.VoiceSample)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<VoiceResponse> CreateVoice(
        [FromForm] CreateVoiceRequest request, [FromServices] IVoiceCreator creator, CancellationToken ct)
    {
        await using var recording = request.Recording.OpenReadStream();
        return VoiceResponse.From(await creator.CreateAsync(request.ToCommand(Owner, recording), ct));
    }
}
