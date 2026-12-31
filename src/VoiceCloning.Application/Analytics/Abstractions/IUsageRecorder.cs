namespace VoiceCloning.Application.Analytics;

public interface IUsageRecorder
{
    /// <summary>Adds the event to the current unit of work: it is saved together with the work it counts.</summary>
    void Add(string name, Guid userId);
}
