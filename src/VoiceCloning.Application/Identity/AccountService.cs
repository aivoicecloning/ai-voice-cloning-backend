using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public sealed class AccountService(
    IUserRepository users, IGoogleTokenVerifier google, WalletService wallet, VoiceService voices,
    IUnitOfWork unitOfWork, TimeProvider clock)
{
    public Task<User?> FindAsync(Guid userId, CancellationToken ct) => users.FindAsync(userId, ct);

    /// <summary>A guest can only save a voice. Tokens are granted after signing in.</summary>
    public async Task<User> CreateGuestAsync(CancellationToken ct)
    {
        var user = User.CreateGuest(clock.GetUtcNow());
        users.Add(user);
        await unitOfWork.SaveChangesAsync(ct);
        return user;
    }

    /// <summary>
    /// A returning user gets their account back together with the voices saved before signing in. For a new user the
    /// guest account becomes permanent.
    /// </summary>
    public async Task<User> SignInWithGoogleAsync(string idToken, Guid? currentUserId, CancellationToken ct)
    {
        var identity = await google.VerifyAsync(idToken, ct)
            ?? throw new AppException(ErrorKind.Unauthorized, "google_token_invalid", "Google sign-in failed.");

        var current = currentUserId is { } id ? await users.FindAsync(id, ct) : null;
        var guest = current is { IsGuest: true } ? current : null;

        var existing = await users.FindByGoogleSubjectAsync(identity.Subject, ct);
        if (existing is not null)
        {
            if (guest is not null)
            {
                await voices.TransferAllAsync(guest.Id, existing.Id, ct);
            }

            return existing;
        }

        var user = guest;
        if (user is null)
        {
            user = User.CreateGuest(clock.GetUtcNow());
            users.Add(user);
        }

        user.LinkGoogle(identity.Subject, identity.Email, identity.Name);
        await unitOfWork.SaveChangesAsync(ct);
        await wallet.GrantSignUpBonusAsync(user.Id, ct);
        return user;
    }
}
