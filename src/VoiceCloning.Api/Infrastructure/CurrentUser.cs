using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Infrastructure;

public interface ICurrentUser
{
    Guid? Id { get; }
    Task<User?> FindAsync(CancellationToken ct);
    Task<User> GetAsync(CancellationToken ct);
    Task<User> GetSignedInAsync(CancellationToken ct);
    Task SignInAsync(User user);
    Task SignOutAsync();
}

/// <summary>The cookie owner, or the key owner on routes that explicitly require API keys.</summary>
internal sealed class CurrentUser(IHttpContextAccessor accessor, IUserReader users) : ICurrentUser
{
    private HttpContext Context => accessor.HttpContext ?? throw new InvalidOperationException("No HTTP request.");

    public Guid? Id =>
        Guid.TryParse(Context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public async Task<User?> FindAsync(CancellationToken ct) =>
        Id is { } id ? await users.FindAsync(id, ct) : null;

    /// <summary>A valid cookie can outlive its account, for example after guest data has expired.</summary>
    public async Task<User> GetAsync(CancellationToken ct) =>
        await FindAsync(ct) ?? throw new AppException(ErrorKind.Unauthorized, "session_required", "Start a session.");

    /// <summary>For everything that spends or buys tokens.</summary>
    public async Task<User> GetSignedInAsync(CancellationToken ct) =>
        await FindAsync(ct) is { IsGuest: false } user
            ? user
            : throw new AppException(ErrorKind.Unauthorized, "sign_in_required", "Sign in first.");

    public Task SignInAsync(User user)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, user.Id.ToString())];
        if (user.Email is { } email)
        {
            claims.Add(new Claim(ClaimTypes.Email, email));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return Context.SignInAsync(new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
    }

    public Task SignOutAsync() => Context.SignOutAsync();
}
