using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobRepository
{
    /// <summary>The number for a new recording of the text in the language.</summary>
    Task<int> GetNextNumberAsync(Guid textId, string language, CancellationToken ct);
    Task<int> CountActiveAsync(Guid userId, CancellationToken ct);

    void Add(SpeechJob job);
}
