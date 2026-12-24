using Microsoft.AspNetCore.Mvc;
using VoiceCloning.Api.Contracts;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/region")]
public sealed class RegionController : ControllerBase
{
    /// <summary>Set by the network in front of the site: Cloudflare, or a reverse proxy that knows countries.</summary>
    private static readonly string[] Headers = ["CF-IPCountry", "X-Country-Code"];

    /// <summary>What Cloudflare says when it does not know the country, and for visitors who come through Tor.</summary>
    private static readonly string[] Unknown = ["XX", "T1"];

    /// <summary>
    /// The country decides which questions about personal data are asked. A visitor who sends a false one deceives only themselves.
    /// </summary>
    [HttpGet]
    [ResponseCache(NoStore = true)]
    public RegionResponse Get() => new(Headers
        .Select(name => Request.Headers[name].ToString().ToUpperInvariant())
        .FirstOrDefault(country => country.Length == 2 && country.All(char.IsAsciiLetterOrDigit) && !Unknown.Contains(country)));
}
