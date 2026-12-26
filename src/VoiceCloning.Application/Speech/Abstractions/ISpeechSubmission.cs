using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechSubmission
{
    Task<SpeechJob> OrderAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct);
}
