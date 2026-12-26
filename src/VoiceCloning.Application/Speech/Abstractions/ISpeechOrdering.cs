using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechOrdering
{
    Task<SpeechJob> CreateAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}
