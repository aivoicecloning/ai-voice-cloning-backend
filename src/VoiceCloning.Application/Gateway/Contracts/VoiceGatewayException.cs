namespace VoiceCloning.Application.Gateway;

public sealed class VoiceGatewayException(string code, bool isTransient, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public string Code { get; } = code;
    public bool IsTransient { get; } = isTransient;
}
