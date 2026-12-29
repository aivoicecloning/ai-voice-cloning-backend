using VoiceCloning.Application.Billing;

namespace VoiceCloning.Api.Contracts;

public sealed record SessionResponse(
    bool IsGuest, string? Email, string? DisplayName, int Balance, int MaxCharacters, bool IsAdmin,
    SubscriptionView? Subscription, Guid AccountId, bool TrainingIncluded, IReadOnlyList<Guid> ActiveTrainingVoiceIds,
    bool AllowExternal, bool ApiIncluded);
