using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceReader
{
    Task<IReadOnlyList<Voice>> ListAsync(Guid? userId, string? language, CancellationToken ct);
    Task<Voice> GetAvailableAsync(Guid voiceId, Guid? userId, CancellationToken ct);
    Task<Stream> OpenSampleAsync(Voice voice, CancellationToken ct);
}
