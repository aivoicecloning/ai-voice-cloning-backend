using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <summary>
/// Jobs that may only use our own engine wait separately from those that may use external services. Our engine can be
/// slow, and the others must not wait for it.
/// </summary>
public enum SpeechLane
{
    Own,
    External,
}
