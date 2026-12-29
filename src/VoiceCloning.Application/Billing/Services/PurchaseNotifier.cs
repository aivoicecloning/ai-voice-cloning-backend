using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <summary>Confirms purchases and withdrawals by email. What could not be sent is sent on the next pass.</summary>
internal sealed class PurchaseNotifier(
    IPaymentOrderRepository orders, IPurchaseMailer mailer, IUnitOfWork unitOfWork, TimeProvider clock,
    ILogger<PurchaseNotifier> logger) : IPurchaseNotifier
{
    private const int BatchSize = 20;

    public async Task RunAsync(CancellationToken ct)
    {
        if (!mailer.IsReady)
        {
            return;
        }

        await SendAsync(await orders.ListUnconfirmedAsync(BatchSize, ct), mailer.SendPurchaseAsync, (o, now) => o.MarkConfirmed(now), ct);
        await SendAsync(
            await orders.ListUnconfirmedWithdrawalsAsync(BatchSize, ct), mailer.SendWithdrawalAsync, (o, now) => o.MarkWithdrawalConfirmed(now), ct);
    }

    /// <summary>One letter that cannot be sent does not hold up the others.</summary>
    private async Task SendAsync(
        IReadOnlyList<PaymentOrder> found, Func<PaymentOrder, CancellationToken, Task> send,
        Action<PaymentOrder, DateTimeOffset> mark, CancellationToken ct)
    {
        foreach (var order in found)
        {
            try
            {
                await send(order, ct);
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogError(exception, "The letter about order {OrderId} was not sent", order.Id);
                continue;
            }

            mark(order, clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(ct);
            logger.LogInformation("The buyer was told about order {OrderId}", order.Id);
        }
    }
}
