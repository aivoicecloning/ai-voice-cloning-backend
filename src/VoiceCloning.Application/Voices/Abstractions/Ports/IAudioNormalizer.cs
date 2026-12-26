namespace VoiceCloning.Application.Voices;

public interface IAudioNormalizer
{
    /// <summary>Converts any supported recording to mono WAV, cut to the given length. A quiet one is made louder.</summary>
    /// <exception cref="InvalidAudioException">The upload is not readable audio.</exception>
    Task<NormalizedAudio> NormalizeAsync(Stream input, TimeSpan maxDuration, CancellationToken ct);
}
