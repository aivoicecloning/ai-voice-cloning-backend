using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public interface IAnalyticsCleanup
{
    Task DeleteAllForUserAsync(Guid userId, CancellationToken ct);
}
