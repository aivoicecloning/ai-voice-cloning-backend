using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IAccountService
{
    Task<User> CreateGuestAsync(CancellationToken ct);
    Task<User> SignInWithGoogleAsync(
        string? idToken, string? accessToken, Guid? currentUserId, CancellationToken ct);
    Task<User> SignInWithTelegramAsync(string idToken, Guid? currentUserId, CancellationToken ct);
}
