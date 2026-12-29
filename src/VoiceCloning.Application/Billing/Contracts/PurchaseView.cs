namespace VoiceCloning.Application.Billing;

/// <param name="Months">Zero for a single purchase.</param>
public sealed record PurchaseView(
    Guid Id, string PackageId, int Tokens, int Months, DateTimeOffset PaidAt, DateTimeOffset? WithdrawnAt);
