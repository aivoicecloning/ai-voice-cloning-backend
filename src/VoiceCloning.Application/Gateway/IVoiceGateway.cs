namespace VoiceCloning.Application.Gateway;

/// <summary>
/// The only door to speech synthesis and translation. Which engine or vendor does the work is not known here.
/// </summary>
public interface IVoiceGateway
{
    Task<GatewayCapabilities> GetCapabilitiesAsync(CancellationToken ct);
    /// <summary>Returns a text that is already in the target language unchanged.</summary>
    Task<string> TranslateAsync(string text, string targetLanguage, CancellationToken ct);
    Task<SynthesizedSpeech> SynthesizeAsync(SynthesisRequest request, CancellationToken ct);
}

/// <param name="Languages">What voices speak.</param>
/// <param name="Translations">What a text can be translated into.</param>
public sealed record GatewayCapabilities(IReadOnlyList<string> Languages, IReadOnlyList<string> Translations);

public sealed record SynthesisRequest(
    string Text, string Language, Stream Sample, string? SampleTranscript, bool AllowExternal);

public sealed record SynthesizedSpeech(byte[] Audio, string ContentType, bool UsedFallback);

public sealed class VoiceGatewayException(string code, bool isTransient, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public string Code { get; } = code;
    public bool IsTransient { get; } = isTransient;
}
