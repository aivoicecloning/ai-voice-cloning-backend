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

public interface IVoiceTrainingRepository
{
    Task<IReadOnlyList<Guid>> ActiveVoiceIdsAsync(Guid userId, CancellationToken ct);
    Task<VoiceTraining?> FindLatestAsync(Guid voiceId, CancellationToken ct);
    Task<IReadOnlyList<VoiceTraining>> ListAsync(Guid voiceId, CancellationToken ct);
    Task<IReadOnlyList<VoiceTraining>> ListUnfinishedAsync(CancellationToken ct);

    /// <summary>Failed and cancelled ones do not count.</summary>
    Task<int> CountAsync(Guid userId, DateTimeOffset since, CancellationToken ct);

    Task<bool> TryAddWithinQuotaAsync(VoiceTraining training, int limit, DateTimeOffset since, CancellationToken ct);
    void Remove(VoiceTraining training);
}

/// <summary>Files that a rented GPU can reach through links that expire.</summary>
public interface ITrainingFiles
{
    /// <summary>Without a bucket voices cannot be trained.</summary>
    bool IsEnabled { get; }
    Task SaveAsync(string key, Stream content, CancellationToken ct);
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    Task<Stream> OpenReadAsync(string key, CancellationToken ct);
    Task DeleteAsync(string key, CancellationToken ct);
    Uri GetReadLink(string key, TimeSpan lifetime);
    Uri GetWriteLink(string key, TimeSpan lifetime);
}

public interface IAudioNormalizer
{
    /// <summary>Converts any supported recording to mono WAV, cut to the given length.</summary>
    /// <exception cref="InvalidAudioException">The upload is not readable audio.</exception>
    Task<NormalizedAudio> NormalizeAsync(Stream input, TimeSpan maxDuration, CancellationToken ct);
}

public sealed record NormalizedAudio(byte[] Wav, TimeSpan Duration);

public sealed class InvalidAudioException(string message) : Exception(message);
