using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed record VoiceTrainingResponse(Guid Id, VoiceTrainingStatus Status, string? ErrorCode, DateTimeOffset CreatedAt)
{
    public static VoiceTrainingResponse From(VoiceTraining training) =>
        new(training.Id, training.Status, training.ErrorCode, training.CreatedAt);
}
