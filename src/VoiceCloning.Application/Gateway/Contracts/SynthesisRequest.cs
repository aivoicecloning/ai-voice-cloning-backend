namespace VoiceCloning.Application.Gateway;

/// <param name="Adapter">A link to the trained voice. An engine that cannot use it speaks by the sample.</param>
public sealed record SynthesisRequest(
    string Text, string Language, Stream Sample, string? SampleTranscript, bool AllowExternal,
    Uri? Adapter = null, int? Seed = null);
