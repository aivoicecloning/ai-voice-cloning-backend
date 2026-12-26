using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceCreator
{
    Task<Voice> CreateAsync(CreateVoiceCommand command, CancellationToken ct);
}
