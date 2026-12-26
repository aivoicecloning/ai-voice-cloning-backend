namespace VoiceCloning.Application.Analytics;

public interface IAnalyticsCleanup
{
    Task DeleteAllForUserAsync(Guid userId, CancellationToken ct);
}
