using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public interface ISpeechJobRecovery : IBackgroundPass;
