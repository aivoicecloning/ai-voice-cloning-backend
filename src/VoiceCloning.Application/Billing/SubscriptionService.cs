using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

/// <param name="TokensLeft">In this month.</param>
/// <param name="RefillsAt">When the tokens become full again without another payment.</param>
public sealed record SubscriptionView(
    string PackageId, int MonthlyTokens, int TokensLeft, DateTimeOffset? RefillsAt, DateTimeOffset PaidUntil, bool IsCanceled);

public interface ISubscriptionReader
{
    Task<SubscriptionView?> FindAsync(Guid userId, CancellationToken ct);
}

public interface ISubscriptionCancellation
{
    Task CancelAsync(Guid userId, CancellationToken ct);
}

public interface ISubscriptionPayments
{
    Task<bool> WillBePaidAgainAsync(Guid userId, CancellationToken ct);
    Task PayAsync(PaymentOrder order, Guid subscriptionId, SubscriptionPayment payment, CancellationToken ct);
    Task MarkCanceledAsync(Guid subscriptionId, CancellationToken ct);
    Task RevokeAsync(Guid subscriptionId, Guid paymentId, CancellationToken ct);
}

internal sealed class SubscriptionService(
    ISubscriptionRepository subscriptions, IPaymentProvider payments, TimeProvider clock, ILogger<SubscriptionService> logger)
    : ISubscriptionReader, ISubscriptionCancellation, ISubscriptionPayments
{
    /// <summary>The one that is going to be paid again, otherwise the one that works longer.</summary>
    public async Task<SubscriptionView?> FindAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var found = (await subscriptions.GetActiveAsync(userId, now, ct))
            .OrderBy(s => s.CanceledAt is not null).ThenByDescending(s => s.PeriodEnd).FirstOrDefault();
        return found is null
            ? null
            : new SubscriptionView(
                found.PackageId, found.MonthlyTokens, found.GetTokens(now), found.GetNextMonth(now), found.PeriodEnd,
                found.CanceledAt is not null);
    }

    public async Task<bool> WillBePaidAgainAsync(Guid userId, CancellationToken ct) =>
        (await subscriptions.GetActiveAsync(userId, clock.GetUtcNow(), ct)).Any(s => s.CanceledAt is null);

    /// <summary>
    /// Stops the payments. Tokens stay until the end of the paid time. Also covers subscriptions whose payment is late:
    /// the payment system still tries to charge them.
    /// </summary>
    public async Task CancelAsync(Guid userId, CancellationToken ct)
    {
        foreach (var subscription in await subscriptions.GetNotCanceledAsync(userId, ct))
        {
            await payments.CancelSubscriptionAsync(subscription.Id, ct);
            await subscriptions.ChangeAsync(subscription.Id, (s, now) => s.Cancel(now), ct);
            logger.LogInformation("Subscription {SubscriptionId} canceled by its owner", subscription.Id);
        }
    }

    /// <summary>Safe to call repeatedly.</summary>
    public Task PayAsync(PaymentOrder order, Guid subscriptionId, SubscriptionPayment payment, CancellationToken ct) =>
        subscriptions.PayAsync(new Subscription(subscriptionId, order.UserId, order.PackageId, order.Tokens, payment), payment, ct);

    public Task MarkCanceledAsync(Guid subscriptionId, CancellationToken ct) =>
        subscriptions.ChangeAsync(subscriptionId, (s, now) => s.Cancel(now), ct);

    /// <summary>The money for one of the payments has been returned. Earlier periods are over anyway.</summary>
    public Task RevokeAsync(Guid subscriptionId, Guid paymentId, CancellationToken ct) =>
        subscriptions.ChangeAsync(subscriptionId, (s, now) =>
        {
            if (s.PaymentId == paymentId)
            {
                s.EndNow(now);
            }
        }, ct);
}
