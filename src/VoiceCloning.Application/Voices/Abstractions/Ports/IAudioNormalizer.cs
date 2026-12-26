using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IAudioNormalizer
{
    /// <summary>Converts any supported recording to mono WAV, cut to the given length.</summary>
    /// <exception cref="InvalidAudioException">The upload is not readable audio.</exception>
    Task<NormalizedAudio> NormalizeAsync(Stream input, TimeSpan maxDuration, CancellationToken ct);
}
