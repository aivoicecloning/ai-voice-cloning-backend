using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

/// <param name="IsAllowed">The person may start a training now.</param>
public sealed record VoiceTrainingState(bool IsAllowed, VoiceTraining? Latest, string? UnavailableCode);
