namespace VoiceCloning.Application.Gateway;

public interface ISpeechGateway
{
    /// <summary>Returns a text that is already in the target language unchanged.</summary>
    Task<string> TranslateAsync(string text, string targetLanguage, CancellationToken ct);
    Task<SynthesizedSpeech> SynthesizeAsync(SynthesisRequest request, CancellationToken ct);
}
