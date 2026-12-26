using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public sealed record NormalizedAudio(byte[] Wav, TimeSpan Duration);
