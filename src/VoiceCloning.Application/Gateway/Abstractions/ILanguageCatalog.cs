namespace VoiceCloning.Application.Gateway;

public interface ILanguageCatalog
{
    Task<GatewayCapabilities> GetAsync(CancellationToken ct);
}
