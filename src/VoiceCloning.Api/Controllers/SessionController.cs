using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/session")]
public sealed class SessionController(
    ICurrentUser currentUser, IAccountService accounts, IWalletReader wallet,
    ISubscriptionReader subscriptions, ITrainingAccessReader training, IPlanService plans,
    IOptions<SpeechOptions> speech, IOptions<AdminOptions> admin) : ControllerBase
{
    /// <summary>Returns 204 when the visitor has no session yet, so that reading a page never creates an account.</summary>
    [HttpGet]
    public async Task<ActionResult<SessionResponse>> Get(CancellationToken ct) =>
        await currentUser.FindAsync(ct) is { } user ? await ToResponseAsync(user, ct) : NoContent();

    [HttpPost]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<SessionResponse> Start(CancellationToken ct)
    {
        var user = await currentUser.FindAsync(ct);
        if (user is null)
        {
            user = await accounts.CreateGuestAsync(ct);
            await currentUser.SignInAsync(user);
        }

        return await ToResponseAsync(user, ct);
    }

    [HttpPost("google")]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<SessionResponse> SignInWithGoogle(GoogleSignInRequest request, CancellationToken ct)
    {
        var user = await accounts.SignInWithGoogleAsync(request.IdToken, request.AccessToken, currentUser.Id, ct);
        await currentUser.SignInAsync(user);
        return await ToResponseAsync(user, ct);
    }

    [HttpPost("telegram")]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<SessionResponse> SignInWithTelegram(TelegramSignInRequest request, CancellationToken ct)
    {
        var user = await accounts.SignInWithTelegramAsync(request.IdToken, currentUser.Id, ct);
        await currentUser.SignInAsync(user);
        return await ToResponseAsync(user, ct);
    }

    /// <summary>Whether voice samples and texts may go to third-party services when our own engines fail.</summary>
    [HttpPut("external-consent")]
    public async Task<SessionResponse> AllowExternal(ExternalConsentRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await accounts.AllowExternalAsync(user, request.IsAllowed, ct);
        return await ToResponseAsync(user, ct);
    }

    [HttpDelete]
    public async Task<NoContentResult> SignOutUser()
    {
        await currentUser.SignOutAsync();
        return NoContent();
    }

    /// <summary>Deletes the account with all voices and recordings.</summary>
    [HttpDelete("account")]
    public async Task<NoContentResult> DeleteAccount([FromServices] IUserDataEraser eraser, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        await eraser.EraseAsync(user.Id, ct);
        await currentUser.SignOutAsync();
        return NoContent();
    }

    private async Task<SessionResponse> ToResponseAsync(User user, CancellationToken ct)
    {
        var access = user.IsGuest ? new TrainingAccess(false, []) : await training.GetAsync(user.Id, ct);
        return new SessionResponse(
            user.IsGuest, user.Email, user.DisplayName, await wallet.GetBalanceAsync(user.Id, ct),
            speech.Value.MaxCharacters, admin.Value.IsAdmin(user.Email), await subscriptions.FindAsync(user.Id, ct),
            user.Id, access.Included, access.ActiveVoiceIds, user.AllowsExternal,
            !user.IsGuest && (await plans.GetLimitsAsync(user.Id, ct)).Api);
    }
}
