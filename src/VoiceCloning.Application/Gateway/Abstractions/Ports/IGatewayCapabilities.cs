namespace VoiceCloning.Application.Gateway;

public interface IGatewayCapabilities
{
    Task<GatewayCapabilities> GetCapabilitiesAsync(CancellationToken ct);
}
