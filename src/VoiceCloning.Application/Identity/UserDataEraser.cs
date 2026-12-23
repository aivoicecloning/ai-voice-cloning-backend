using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Application.Identity;

/// <summary>Removes a person's voices, recordings and account. Voice samples are biometric data, so files go first.</summary>
public sealed class UserDataEraser(
    VoiceService voices, SpeechService speech, ProjectService projects, IWalletRepository wallets,
    IUserRepository users, ILogger<UserDataEraser> logger)
{
    public async Task EraseAsync(Guid userId, CancellationToken ct)
    {
        await speech.DeleteAllAsync(userId, ct);
        await projects.DeleteAllAsync(userId, ct);
        await voices.DeleteAllAsync(userId, ct);
        await wallets.DeleteAsync(userId, ct);
        await users.DeleteAsync(userId, ct);
        logger.LogInformation("Erased all data of user {UserId}", userId);
    }
}
