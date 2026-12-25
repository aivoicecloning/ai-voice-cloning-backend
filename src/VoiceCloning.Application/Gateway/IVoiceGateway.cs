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

    /// <summary>Returns the identifier of the training at the gateway.</summary>
    Task<string> StartTrainingAsync(TrainingRequest request, CancellationToken ct);
    Task<TrainingStatus> GetTrainingStatusAsync(string id, CancellationToken ct);
    Task CancelTrainingAsync(string id, CancellationToken ct);
}

/// <param name="Languages">What voices speak.</param>
/// <param name="Translations">What a text can be translated into.</param>
public sealed record GatewayCapabilities(IReadOnlyList<string> Languages, IReadOnlyList<string> Translations);

/// <param name="Adapter">A link to the trained voice. An engine that cannot use it speaks by the sample.</param>
public sealed record SynthesisRequest(
    string Text, string Language, Stream Sample, string? SampleTranscript, bool AllowExternal,
    Uri? Adapter = null);

/// <param name="Recording">A link for reading.</param>
/// <param name="Adapter">A link for writing the trained voice.</param>
/// <param name="Result">A link for writing the report.</param>
public sealed record TrainingRequest(string Language, Uri Recording, Uri Adapter, Uri Result);

public enum TrainingStatus
{
    Queued,
    Running,
    Completed,
    Failed,
    Cancelled,
}

public sealed record SynthesizedSpeech(byte[] Audio, string ContentType, bool UsedFallback);

public sealed class VoiceGatewayException(string code, bool isTransient, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public string Code { get; } = code;
    public bool IsTransient { get; } = isTransient;
}
