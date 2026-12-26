namespace VoiceCloning.Application.Gateway;

public sealed record SynthesizedSpeech(byte[] Audio, string ContentType, bool UsedFallback);
