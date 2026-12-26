using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <param name="TotalAmount">All money returned for the order so far. Missing when it was returned completely.</param>
public sealed record OrderRefund(Guid Id, decimal? TotalAmount);
