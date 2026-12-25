using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Api.Controllers;

public sealed record SpeechOrder(Guid VoiceId, [Required] string Text, string? Language, Guid? ProjectId, Guid? TextId);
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
    ICurrentUser currentUser, ILanguageCatalog languages, IVoiceReader voices, IVoiceManagement management, SpeechService speech,
    ProjectService projects, IWalletReader wallet, IVoiceTrainingService trainings, ICurrentApiKey apiKeys) : ControllerBase
{
    private Guid Owner => currentUser.Id!.Value;

    /// <summary>Cheap check for an MCP handshake or a notification. No wallet or gateway calls.</summary>
    [HttpGet("access")]
    public object Access()
    {
        var key = apiKeys.Key!;
        return new
        {
            canCreate = key.CanCreate,
            canReadLibrary = key.CanReadLibrary,
            canManage = key.CanManage,
            tokenLimit = key.TokenLimit,
            tokensSpent = key.TokensSpent,
            tokensRefunded = key.TokensRefunded,
            orders = key.Orders,
            lastUsedAt = key.LastUsedAt,
        };
    }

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
    [RequestSizeLimit(UploadLimits.VoiceSample)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<VoiceResponse> CreateVoice([FromForm] CreateVoiceRequest request, CancellationToken ct)
    {
        await using var recording = request.Recording.OpenReadStream();
        return VoiceResponse.From(await management.CreateAsync(new CreateVoiceCommand(
            Owner, request.Name, request.Language, recording, request.Transcript, request.ConsentConfirmed), ct));
    }

    [HttpGet("voices/{id:guid}/training")]
    public async Task<VoiceTrainingStateResponse> Training(Guid id, CancellationToken ct)
    {
        var state = await trainings.GetAsync(id, Owner, isUnlimited: false, ct);
        if (state.Latest is { } latest && !CanReadObject(latest.ApiKeyId))
        {
            throw AppException.NotFound("Training");
        }

        return new VoiceTrainingStateResponse(
            state.IsAllowed, state.Latest is { } training ? VoiceTrainingResponse.From(training) : null);
    }

    [HttpPost("voices/{id:guid}/training")]
    [Authorize(Policy = Policies.Create)]
    [RequestSizeLimit(UploadLimits.Training)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimits.Training)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> StartTraining(Guid id, [FromForm] TrainVoiceRequest request, CancellationToken ct)
    {
        await using var recording = request.Recording.OpenReadStream();
        var training = await trainings.StartAsync(
            id, Owner, recording, request.ConsentConfirmed, isUnlimited: false, ct);
        return AcceptedAtAction(nameof(Training), new { id }, VoiceTrainingResponse.From(training));
    }

    [HttpDelete("voices/{id:guid}/training")]
    [Authorize(Policy = Policies.Control)]
    public async Task<NoContentResult> CancelTraining(Guid id, CancellationToken ct)
    {
        var key = apiKeys.Key!;
        var state = await trainings.GetAsync(id, Owner, isUnlimited: false, ct);
        if (state.Latest is { } latest && latest.ApiKeyId != key.Id && !key.CanManage)
        {
            throw AppException.NotFound("Training");
        }

        await trainings.CancelAsync(id, Owner, ct);
        return NoContent();
    }

    [HttpPost("speech")]
    [Authorize(Policy = Policies.Create)]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<AcceptedAtActionResult> CreateSpeech(SpeechOrder order, CancellationToken ct)
    {
        var job = await speech.CreateAsync(Owner, new CreateSpeechCommand(
            order.VoiceId, order.Text, order.Language, AllowExternal: false, order.ProjectId, order.TextId), ct);
        return AcceptedAtAction(nameof(Recording), new { id = job.Id }, RecordingInfo.From(job));
    }

    [HttpGet("speech/{id:guid}")]
    public async Task<RecordingInfo> Recording(Guid id, CancellationToken ct)
    {
        var job = await speech.GetAsync(id, Owner, ct);
        if (!CanReadObject(job.ApiKeyId))
        {
            throw AppException.NotFound("Recording");
        }

        return RecordingInfo.From(job);
    }

    [HttpGet("speech/{id:guid}/audio")]
    public async Task<FileStreamResult> Audio(Guid id, CancellationToken ct)
    {
        var job = await speech.GetAsync(id, Owner, ct);
        if (!CanReadObject(job.ApiKeyId))
        {
            throw AppException.NotFound("Recording");
        }

        var (stream, contentType) = await speech.OpenAudioAsync(id, Owner, ct);
        return File(stream, contentType, enableRangeProcessing: true);
    }

    /// <summary>
    /// A basic key sees what it ordered itself. The whole library, including work started in the studio,
    /// needs the separate library permission.
    /// </summary>
    private bool CanReadObject(Guid? apiKeyId) =>
        apiKeys.Key is { } key && (key.CanReadLibrary || apiKeyId == key.Id);
}
