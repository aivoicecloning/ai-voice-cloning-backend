using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechFailureHandler
{
    Task RecoverAbandonedAsync(SpeechJob job, CancellationToken ct);
    Task HandleFailureAsync(
        SpeechJob job, string errorCode, bool isTransient, Exception? exception, CancellationToken ct);
}
