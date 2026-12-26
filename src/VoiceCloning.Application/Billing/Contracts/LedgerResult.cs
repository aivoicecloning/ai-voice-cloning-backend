using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public enum LedgerResult
{
    Applied,
    AlreadyApplied,
    InsufficientFunds,
    KeyLimitExceeded,
}
