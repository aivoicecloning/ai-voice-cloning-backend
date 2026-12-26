using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <param name="Months">For how many months one payment pays, zero for a single purchase.</param>
public sealed record PackagePrice(decimal Amount, string Currency, int Months, bool AcceptsPromo);
