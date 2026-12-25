using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IAccountService
{
    Task<User> CreateGuestAsync(CancellationToken ct);
    Task<User> SignInWithGoogleAsync(
        string? idToken, string? accessToken, Guid? currentUserId, CancellationToken ct);
    Task<User> SignInWithTelegramAsync(string idToken, Guid? currentUserId, CancellationToken ct);
}

internal sealed class AccountService(
    IUserRepository users, IGoogleTokenVerifier google, ITelegramTokenVerifier telegram, ISignUpBonus wallet,
    IVoiceOwnership voices, IUnitOfWork unitOfWork, TimeProvider clock) : IAccountService
{
    /// <summary>A guest can only save a voice. Tokens are granted after signing in.</summary>
    public async Task<User> CreateGuestAsync(CancellationToken ct)
    {
        var user = User.CreateGuest(clock.GetUtcNow());
        users.Add(user);
        await unitOfWork.SaveChangesAsync(ct);
        return user;
    }

    public async Task<User> SignInWithGoogleAsync(
        string? idToken, string? accessToken, Guid? currentUserId, CancellationToken ct)
    {
        var identity = (idToken, accessToken) switch
        {
            ({ } token, _) => await google.VerifyIdTokenAsync(token, ct),
            (_, { } token) => await google.VerifyAccessTokenAsync(token, ct),
            _ => null,
        } ?? throw new AppException(ErrorKind.Unauthorized, "google_token_invalid", "Google sign-in failed.");
        var existing = await users.FindByGoogleSubjectAsync(identity.Subject, ct);
        return await SignInAsync(
            existing, user => user.LinkGoogle(identity.Subject, identity.Email, identity.Name), currentUserId, ct);
    }

    public async Task<User> SignInWithTelegramAsync(string idToken, Guid? currentUserId, CancellationToken ct)
    {
        var identity = await telegram.VerifyAsync(idToken, ct)
            ?? throw new AppException(ErrorKind.Unauthorized, "telegram_token_invalid", "Telegram sign-in failed.");
        var existing = await users.FindByTelegramIdAsync(identity.Id, ct);
        return await SignInAsync(
            existing, user => user.LinkTelegram(identity.Id, identity.Name), currentUserId, ct);
    }

    /// <summary>
    /// A returning user gets their account back together with the voices saved before signing in. For a new user the
    /// guest account becomes permanent. The bonus is attempted every time, in case an earlier sign-in was interrupted
    /// before granting it.
    /// </summary>
    private async Task<User> SignInAsync(
        User? existing, Action<User> link, Guid? currentUserId, CancellationToken ct)
    {
        var current = currentUserId is { } id ? await users.FindAsync(id, ct) : null;
        var guest = current is { IsGuest: true } ? current : null;

        if (existing is not null)
        {
            if (guest is not null)
            {
                await voices.TransferAllAsync(guest.Id, existing.Id, ct);
            }

            await wallet.GrantSignUpBonusAsync(existing.Id, ct);
            return existing;
        }

        var user = guest;
        if (user is null)
        {
            user = User.CreateGuest(clock.GetUtcNow());
            users.Add(user);
        }

        link(user);
        await unitOfWork.SaveChangesAsync(ct);
        await wallet.GrantSignUpBonusAsync(user.Id, ct);
        return user;
    }
}
