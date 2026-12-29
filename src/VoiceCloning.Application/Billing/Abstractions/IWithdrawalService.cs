using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Billing;

/// <summary>The right to withdraw from a contract made online. Money is returned by a person, not by this service.</summary>
public interface IWithdrawalService
{
    /// <summary>Purchases that can be withdrawn from or have been, the newest first.</summary>
    Task<IReadOnlyList<PurchaseView>> ListAsync(Guid userId, CancellationToken ct);

    /// <summary>Safe to call repeatedly: only the first statement counts.</summary>
    Task WithdrawAsync(Guid orderId, User user, string name, string email, CancellationToken ct);
}
