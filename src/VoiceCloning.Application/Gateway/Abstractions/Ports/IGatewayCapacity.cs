namespace VoiceCloning.Application.Gateway;

public interface IGatewayCapacity
{
    /// <summary>How many recordings can be made at once now. It changes with the computers the gateway can get.</summary>
    Task<int> GetCapacityAsync(CancellationToken ct);
}
