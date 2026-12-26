using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

/// <param name="IsAllowed">The person may start a training now.</param>
public sealed record VoiceTrainingStateResponse(bool IsAllowed, VoiceTrainingResponse? Latest, string? UnavailableCode)
{
    public static VoiceTrainingStateResponse From(VoiceTrainingState state) =>
        new(state.IsAllowed, state.Latest is { } training ? VoiceTrainingResponse.From(training) : null, state.UnavailableCode);
}
