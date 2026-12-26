namespace VoiceCloning.Application.Common;

/// <summary>One scoped iteration. The worker owns scheduling and creates a scope per tick.</summary>
public interface IBackgroundPass
{
    Task RunAsync(CancellationToken ct);
}
