using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public sealed class InvalidAudioException(string message) : Exception(message);
