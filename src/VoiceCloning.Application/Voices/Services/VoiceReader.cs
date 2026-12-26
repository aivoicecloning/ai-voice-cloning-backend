using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

internal sealed class VoiceReader(IVoiceRepository voices, IFileStorage files) : IVoiceReader
{
    public Task<IReadOnlyList<Voice>> ListAsync(Guid? userId, string? language, CancellationToken ct) =>
        voices.ListAvailableAsync(userId, language, ct);

    public async Task<Voice> GetAvailableAsync(Guid voiceId, Guid? userId, CancellationToken ct)
    {
        var voice = await voices.FindAsync(voiceId, ct);
        return voice is not null && (voice.IsPreset || (userId is { } id && voice.IsAvailableTo(id)))
            ? voice
            : throw AppException.NotFound("Voice");
    }

    public Task<Stream> OpenSampleAsync(Voice voice, CancellationToken ct) => files.OpenReadAsync(voice.SampleKey, ct);
}
