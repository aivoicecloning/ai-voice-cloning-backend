namespace VoiceCloning.Application.Analytics;

public interface IAnalyticsTracker
{
    Task TrackAsync(TrackEventCommand command, CancellationToken ct);
}
