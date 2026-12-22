using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public sealed class AccountService(
    IUserRepository users, IGoogleTokenVerifier google, WalletService wallet, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public Task<User?> FindAsync(Guid userId, CancellationToken ct) => users.FindAsync(userId, ct);

    public async Task<User> CreateGuestAsync(CancellationToken ct)
    {
        var user = User.CreateGuest(clock.GetUtcNow());
        users.Add(user);
        await unitOfWork.SaveChangesAsync(ct);
        await wallet.GrantBonusAsync(user.Id, LedgerEntryType.GuestBonus, ct);
        return user;
    }

    /// <summary>
    /// A returning user gets their account back. For a new user the guest account becomes permanent, so nothing
    /// created before signing in is lost.
    /// </summary>
    public async Task<User> SignInWithGoogleAsync(string idToken, Guid? currentUserId, CancellationToken ct)
    {
        var identity = await google.VerifyAsync(idToken, ct)
            ?? throw new AppException(ErrorKind.Unauthorized, "google_token_invalid", "Google sign-in failed.");

        var existing = await users.FindByGoogleSubjectAsync(identity.Subject, ct);
        if (existing is not null)
        {
            return existing;
        }

        var user = currentUserId is { } id ? await users.FindAsync(id, ct) : null;
        if (user is not { IsGuest: true })
        {
            user = User.CreateGuest(clock.GetUtcNow());
            users.Add(user);
        }

        user.LinkGoogle(identity.Subject, identity.Email, identity.Name);
        await unitOfWork.SaveChangesAsync(ct);
        await wallet.GrantBonusAsync(user.Id, LedgerEntryType.SignUpBonus, ct);
        return user;
    }
}
