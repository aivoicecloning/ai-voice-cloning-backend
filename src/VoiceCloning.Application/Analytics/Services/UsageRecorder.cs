using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

/// <summary>
/// Counts what was really made, whichever program ordered it. The browser cannot be asked: the extension, the API,
/// blockers and people who refused the statistics never send an event.
/// </summary>
internal sealed class UsageRecorder(IAnalyticsRepository events, TimeProvider clock) : IUsageRecorder, IUsageSourceWriter
{
    private string? _source;

    public void Set(string source) => _source = source;

    public void Add(string name, Guid userId) =>
        events.Add(AnalyticsEvent.OfAccount(name, userId, _source, clock.GetUtcNow()));
}
