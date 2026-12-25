using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Api.Controllers;

[Tags("Developer")]
public sealed class DeveloperController(
    ICurrentApiKey apiKeys)
    : DeveloperEndpoint(apiKeys)
{
    /// <summary>Cheap check for an MCP handshake or a notification. No wallet or gateway calls.</summary>
    [HttpGet("access")]
    public object Access()
    {
        var key = Key;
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
    public async Task<object> Balance(
        [FromServices] IWalletReader wallet, [FromServices] IOptions<SpeechOptions> limits, CancellationToken ct) =>
        new { balance = await wallet.GetBalanceAsync(Owner, ct), limits.Value.MaxCharacters };
}
