using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public interface IAnalyticsTracker
{
    Task TrackAsync(TrackEventCommand command, CancellationToken ct);
}
