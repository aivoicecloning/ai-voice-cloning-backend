using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceRepository
{
    Task<Voice?> FindAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Voice>> ListAvailableAsync(Guid? userId, string? language, CancellationToken ct);
    Task<IReadOnlyList<Voice>> ListOwnedAsync(Guid ownerId, CancellationToken ct);
    Task<int> CountOwnedAsync(Guid ownerId, CancellationToken ct);
    void Add(Voice voice);
    void Remove(Voice voice);
}

public interface IAudioNormalizer
{
    /// <summary>Converts any supported recording to mono WAV, cut to the given length.</summary>
    /// <exception cref="InvalidAudioException">The upload is not readable audio.</exception>
    Task<NormalizedAudio> NormalizeAsync(Stream input, TimeSpan maxDuration, CancellationToken ct);
}

public sealed record NormalizedAudio(byte[] Wav, TimeSpan Duration);

public sealed class InvalidAudioException(string message) : Exception(message);
