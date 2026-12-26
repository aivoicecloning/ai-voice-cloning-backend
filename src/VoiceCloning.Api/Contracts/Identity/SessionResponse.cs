using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed record SessionResponse(
    bool IsGuest, string? Email, string? DisplayName, int Balance, int MaxCharacters, bool IsAdmin,
    SubscriptionView? Subscription, Guid AccountId, bool TrainingIncluded, IReadOnlyList<Guid> ActiveTrainingVoiceIds);
