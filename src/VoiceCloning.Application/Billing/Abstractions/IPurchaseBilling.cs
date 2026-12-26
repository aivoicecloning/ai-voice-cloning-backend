using Microsoft.Extensions.Options;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IPurchaseBilling
{
    Task CreditPurchaseAsync(PaymentOrder order, CancellationToken ct);
    Task<int> TakeBackPurchaseAsync(PaymentOrder order, OrderRefund refund, CancellationToken ct);
}
