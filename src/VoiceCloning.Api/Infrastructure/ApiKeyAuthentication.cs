using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Identity;

namespace VoiceCloning.Api.Infrastructure;

/// <summary>Opt-in only. A key must never authenticate a session, a purchase or an admin action.</summary>
internal sealed class ApiKeyAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    IApiKeyAuthenticator keys, IApiKeyContextWriter keyContext)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";
    public const string CreateClaim = "can_create";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header)
            || !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            || header.Parameter is not { } secret
            || await keys.AuthenticateAsync(secret, Context.RequestAborted) is not { } key)
        {
            return AuthenticateResult.Fail("A valid API key is required.");
        }

        keyContext.Set(key);
        var identity = new ClaimsIdentity(SchemeName);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, key.UserId.ToString()));
        if (key.CanReadLibrary || key.CanManage) identity.AddClaim(new Claim(Policies.Library, "true"));
        if (key.CanManage) identity.AddClaim(new Claim(Policies.Manage, "true"));
        if (key.CanCreate)
        {
            identity.AddClaim(new Claim(CreateClaim, "true"));
        }

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        return base.HandleChallengeAsync(properties);
    }
}
