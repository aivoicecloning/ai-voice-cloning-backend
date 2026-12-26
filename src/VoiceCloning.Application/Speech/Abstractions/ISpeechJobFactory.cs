using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechJobFactory
{
    Task<SpeechJob> PrepareAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}
