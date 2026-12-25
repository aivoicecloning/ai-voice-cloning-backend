using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Analytics;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Support;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Application.Identity;

public interface IUserDataEraser
{
    Task EraseAsync(Guid userId, CancellationToken ct);
}

/// <summary>Removes a person's voices, recordings and account. Voice samples are biometric data, so files go first.</summary>
internal sealed class UserDataEraser(
    IVoiceCleanup voices, IRecordingCleanup speech, IProjectCleanup projects, IWalletCleanup wallets,
    ISubscriptionCancellation subscriptions, SupportService support, IUserRepository users, IAnalyticsRepository analytics,
    ILogger<UserDataEraser> logger) : IUserDataEraser
{
    public async Task EraseAsync(Guid userId, CancellationToken ct)
    {
        // Must succeed first: nobody could stop the payments of an account that does not exist.
        await subscriptions.CancelAsync(userId, ct);
        await speech.DeleteAllAsync(userId, ct);
        await projects.DeleteAllAsync(userId, ct);
        await voices.DeleteAllAsync(userId, ct);
        await support.DeleteAllAsync(userId, ct);
        await wallets.DeleteAsync(userId, ct);
        await analytics.DeleteAllForUserAsync(userId, ct);
        await users.DeleteAsync(userId, ct);
        logger.LogInformation("Erased all data of user {UserId}", userId);
    }
}
