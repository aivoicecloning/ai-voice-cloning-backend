using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Api.Controllers;

public sealed record SpeechOrder(Guid VoiceId, [Required] string Text, string? Language, Guid? ProjectId);
public sealed record RecordingInfo(Guid Id, SpeechJobStatus Status, string Language, int Cost, string? ErrorCode)
{
    public static RecordingInfo From(SpeechJob job) => new(job.Id, job.Status, job.Language, job.Cost, job.ErrorCode);
}

[ApiController]
[Route("api/v1")]
[Authorize(Policy = Policies.Read)]
[EnableRateLimiting(Policies.Read)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DeveloperController(
    CurrentUser currentUser, LanguageCatalog languages, VoiceService voices, SpeechService speech,
    ProjectService projects, WalletService wallet) : ControllerBase
{
    private Guid Owner => currentUser.Id!.Value;

    /// <summary>Cheap check for an MCP handshake or a notification. No wallet or gateway calls.</summary>
    [HttpGet("access")]
    public object Access() => new { canCreate = User.HasClaim(ApiKeyAuthentication.CreateClaim, "true") };

    [HttpGet("balance")]
    public async Task<object> Balance(CancellationToken ct) =>
        new { balance = await wallet.GetBalanceAsync(Owner, ct), speech.MaxCharacters };

    [HttpGet("languages")]
    public Task<GatewayCapabilities> Languages(CancellationToken ct) => languages.GetAsync(ct);

    [HttpGet("projects")]
    public async Task<IEnumerable<ProjectResponse>> Projects(CancellationToken ct) =>
        (await projects.ListAsync(Owner, ct)).Select(item => ProjectResponse.From(item.Project));

    [HttpGet("voices")]
    public async Task<IEnumerable<VoiceResponse>> Voices(string? language, CancellationToken ct) =>
        (await voices.ListAsync(Owner, language, ct)).Select(VoiceResponse.From);

    [HttpPost("voices")]
    [Authorize(Policy = Policies.Create)]
    [RequestSizeLimit(20 * 1024 * 1024)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<VoiceResponse> CreateVoice([FromForm] CreateVoiceRequest request, CancellationToken ct)
    {
        await using var recording = request.Recording.OpenReadStream();
        return VoiceResponse.From(await voices.CreateAsync(new CreateVoiceCommand(
            Owner, request.Name, request.Language, recording, request.Transcript, request.ConsentConfirmed), ct));
    }

    [HttpPost("speech")]
    [Authorize(Policy = Policies.Create)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> CreateSpeech(SpeechOrder order, CancellationToken ct)
    {
        var job = await speech.CreateAsync(Owner, new CreateSpeechCommand(
            order.VoiceId, order.Text, order.Language, AllowExternal: false, order.ProjectId), ct);
        return AcceptedAtAction(nameof(Recording), new { id = job.Id }, RecordingInfo.From(job));
    }

    [HttpGet("speech/{id:guid}")]
    public async Task<RecordingInfo> Recording(Guid id, CancellationToken ct) =>
        RecordingInfo.From(await speech.GetAsync(id, Owner, ct));

    [HttpGet("speech/{id:guid}/audio")]
    public async Task<FileStreamResult> Audio(Guid id, CancellationToken ct)
    {
        var (stream, contentType) = await speech.OpenAudioAsync(id, Owner, ct);
        return File(stream, contentType, enableRangeProcessing: true);
    }
}
