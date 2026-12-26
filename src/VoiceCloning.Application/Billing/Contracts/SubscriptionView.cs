using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <param name="TokensLeft">In this month.</param>
/// <param name="RefillsAt">When the tokens become full again without another payment.</param>
public sealed record SubscriptionView(
    string PackageId, int MonthlyTokens, int TokensLeft, DateTimeOffset? RefillsAt, DateTimeOffset PaidUntil, bool IsCanceled);
