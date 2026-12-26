using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Api.Contracts;

namespace VoiceCloning.Api.Controllers;

/// <summary>Only a signed-in browser session can manage keys.</summary>
[ApiController]
[Route("api/keys")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ApiKeysController(ICurrentUser currentUser, IApiKeyService keys) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<KeyInfo>> List(CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        return (await keys.ListAsync(user.Id, ct)).Select(KeyInfo.From);
    }

    [HttpPost]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<IssuedKey> Issue(IssueKeyRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        var (key, secret) = await keys.IssueAsync(user.Id, request.Name, request.CanCreate,
            request.CanReadLibrary, request.CanManage, request.TokenLimit, request.WebhookUrl, ct);
        return new IssuedKey(KeyInfo.From(key), secret,
            key.WebhookUrl == null ? null : WebhookPolicy.SigningSecret(key));
    }

    [HttpDelete("{id:guid}")]
    public async Task<NoContentResult> Revoke(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await keys.RevokeAsync(user.Id, id, ct);
        return NoContent();
    }
}
