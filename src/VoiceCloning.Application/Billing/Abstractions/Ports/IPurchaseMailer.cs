using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IPurchaseMailer
{
    /// <summary>False while no mailbox is set up. Letters wait until it is.</summary>
    bool IsReady { get; }

    /// <summary>Confirms the contract and what the buyer has agreed to.</summary>
    Task SendPurchaseAsync(PaymentOrder order, CancellationToken ct);

    /// <summary>Confirms to the buyer that the withdrawal has arrived, and tells the seller about it.</summary>
    Task SendWithdrawalAsync(PaymentOrder order, CancellationToken ct);
}
