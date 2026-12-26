using System.Diagnostics;
using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobProcessor
{
    Task ProcessAsync(Guid jobId, CancellationToken ct);
}
