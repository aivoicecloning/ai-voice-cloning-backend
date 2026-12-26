using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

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
