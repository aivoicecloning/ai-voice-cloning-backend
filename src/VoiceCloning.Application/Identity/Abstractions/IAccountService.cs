using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IAccountService
{
    Task<User> CreateGuestAsync(CancellationToken ct);
    Task<User> SignInWithGoogleAsync(
        string? idToken, string? accessToken, Guid? currentUserId, CancellationToken ct);
    Task<User> SignInWithTelegramAsync(string idToken, Guid? currentUserId, CancellationToken ct);

    /// <summary>Saves whether samples and texts of the person may go to third-party services.</summary>
    Task AllowExternalAsync(User user, bool isAllowed, CancellationToken ct);
}
