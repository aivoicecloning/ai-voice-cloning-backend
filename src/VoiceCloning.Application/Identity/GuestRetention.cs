using VoiceCloning.Application.Common;
using Microsoft.Extensions.Options;

namespace VoiceCloning.Application.Identity;

public sealed class RetentionOptions
{
    public const string Section = "Retention";

    public int GuestDays { get; init; } = 30;
}

public interface IGuestRetention : IBackgroundPass;

/// <summary>Deletes guests and their voice samples after the promised retention period.</summary>
internal sealed class GuestRetention(
    IUserRepository users, IUserDataEraser eraser, IOptions<RetentionOptions> options, TimeProvider clock) : IGuestRetention
{
    private const int BatchSize = 100;

    public async Task RunAsync(CancellationToken ct)
    {
        var expired = await users.FindGuestsCreatedBeforeAsync(
            clock.GetUtcNow().AddDays(-options.Value.GuestDays), BatchSize, ct);
        foreach (var userId in expired)
        {
            if (await users.IsGuestAsync(userId, ct))
            {
                await eraser.EraseAsync(userId, ct);
            }
        }
    }
}
