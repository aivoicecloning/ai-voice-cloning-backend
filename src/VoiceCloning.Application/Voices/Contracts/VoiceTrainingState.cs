using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

/// <param name="IsAllowed">The person may start a training now.</param>
public sealed record VoiceTrainingState(bool IsAllowed, VoiceTraining? Latest, string? UnavailableCode);
