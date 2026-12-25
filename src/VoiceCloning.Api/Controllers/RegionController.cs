using Microsoft.AspNetCore.Mvc;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/region")]
public sealed class RegionController : ControllerBase
{
    /// <summary>
    /// The country decides which questions about personal data are asked. A visitor who sends a false one deceives only themselves.
    /// </summary>
    [HttpGet]
    [ResponseCache(NoStore = true)]
    public RegionResponse Get() => new(ClientNetwork.Country(Request));
}
