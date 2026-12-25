using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Controllers;

public sealed record IssueKeyRequest([Required, MaxLength(60)] string Name, bool CanCreate);

public sealed record KeyInfo(Guid Id, string Name, string Prefix, bool CanCreate, DateTimeOffset CreatedAt)
{
    public static KeyInfo From(ApiKey key) => new(key.Id, key.Name, key.Prefix, key.CanCreate, key.CreatedAt);
}

public sealed record IssuedKey(KeyInfo Key, string Secret);

/// <summary>Only a signed-in browser session can manage keys.</summary>
[ApiController]
[Route("api/keys")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ApiKeysController(CurrentUser currentUser, ApiKeyService keys) : ControllerBase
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
        var (key, secret) = await keys.IssueAsync(user.Id, request.Name, request.CanCreate, ct);
        return new IssuedKey(KeyInfo.From(key), secret);
    }

    [HttpDelete("{id:guid}")]
    public async Task<NoContentResult> Revoke(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await keys.RevokeAsync(user.Id, id, ct);
        return NoContent();
    }
}
