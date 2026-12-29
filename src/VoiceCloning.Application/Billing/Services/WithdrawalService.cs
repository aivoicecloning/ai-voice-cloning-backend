using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Billing;

internal sealed class WithdrawalService(
    IPaymentOrderRepository orders, ISubscriptionCancellation subscriptions, IUnitOfWork unitOfWork, TimeProvider clock,
    ILogger<WithdrawalService> logger) : IWithdrawalService
{
    private const int MaxNameLength = 200;

    public async Task<IReadOnlyList<PurchaseView>> ListAsync(Guid userId, CancellationToken ct) =>
        [.. (await orders.ListPaidSinceAsync(userId, clock.GetUtcNow() - PaymentOrder.WithdrawalPeriod, ct))
            .Select(o => new PurchaseView(o.Id, o.PackageId, o.Tokens, o.Months, o.PaidAt!.Value, o.WithdrawnAt))];

    public async Task WithdrawAsync(Guid orderId, User user, string name, string email, CancellationToken ct)
    {
        (name, email) = (name.Trim(), email.Trim());
        if (name.Length is 0 or > MaxNameLength)
        {
            throw AppException.Validation("name_invalid", "A name is needed.");
        }

        if (!EmailAddress.IsValid(email))
        {
            throw AppException.Validation("email_invalid", "An email for the confirmation is needed.");
        }

        var order = await orders.FindAsync(orderId, ct) is { } found && found.UserId == user.Id
            ? found
            : throw AppException.NotFound("Order");
        if (order.WithdrawnAt is not null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        if (!order.CanWithdraw(now))
        {
            throw new AppException(ErrorKind.Conflict, "withdrawal_expired", "The time to withdraw from this contract is over.");
        }

        // The statement counts from this moment, whatever happens to the payment system afterwards.
        order.Withdraw(name, email, now);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogWarning("Order {OrderId} withdrawn from by its buyer, the money must be returned", order.Id);
        if (order.Months == 0)
        {
            return;
        }

        try
        {
            await subscriptions.CancelAsync(user.Id, ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            logger.LogError(exception, "The subscription of the withdrawn order {OrderId} could not be canceled", order.Id);
        }
    }
}
