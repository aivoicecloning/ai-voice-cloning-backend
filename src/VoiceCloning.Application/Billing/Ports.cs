using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IWalletCleanup
{
    Task DeleteAsync(Guid userId, CancellationToken ct);
}

public interface IWalletRepository : IWalletCleanup
{
    /// <summary>With the tokens that subscriptions give in this month.</summary>
    Task<int> GetBalanceAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Records the entry and moves the balance in one transaction.
    /// </summary>
    Task<LedgerResult> ApplyAsync(LedgerEntry entry, CancellationToken ct);

    /// <summary>
    /// Takes tokens of a refunded order back until <paramref name="totalTokens"/> of them have been returned, but never
    /// more than the person still has. Repeating the same refund changes nothing.
    /// </summary>
    /// <returns>How many tokens were taken.</returns>
    Task<int> TakeBackAsync(PaymentOrder order, Guid refundId, int totalTokens, DateTimeOffset now, CancellationToken ct);

    /// <summary>Takes tokens of the subscriptions first, because they expire.</summary>
    Task<LedgerResult> ChargeAsync(Guid userId, Guid jobId, int tokens, Guid? apiKeyId, CancellationToken ct);

    /// <summary>Returns the tokens of a charge to where they were taken from.</summary>
    Task RefundAsync(Guid userId, Guid jobId, Guid? apiKeyId, CancellationToken ct);
}

public enum LedgerResult
{
    Applied,
    AlreadyApplied,
    InsufficientFunds,
    KeyLimitExceeded,
}

public interface IPaymentOrderRepository
{
    Task<PaymentOrder?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Packages of single purchases that are paid and not refunded completely.</summary>
    Task<IReadOnlyList<string>> ListPurchasedPackagesAsync(Guid userId, CancellationToken ct);

    void Add(PaymentOrder order);
}

public interface ISubscriptionRepository
{
    Task<IReadOnlyList<Subscription>> GetActiveAsync(Guid userId, DateTimeOffset now, CancellationToken ct);

    /// <summary>With those whose paid time is over.</summary>
    Task<IReadOnlyList<Subscription>> GetNotCanceledAsync(Guid userId, CancellationToken ct);

    /// <summary>Adds the subscription, or extends it if it is already known.</summary>
    Task PayAsync(Subscription subscription, SubscriptionPayment payment, CancellationToken ct);

    /// <summary>Changes nothing if there is no such subscription. Nobody spends its tokens meanwhile.</summary>
    Task ChangeAsync(Guid id, Action<Subscription, DateTimeOffset> change, CancellationToken ct);
}

/// <param name="Months">For how many months one payment pays, zero for a single purchase.</param>
public sealed record PackagePrice(decimal Amount, string Currency, int Months, bool AcceptsPromo);

public sealed record Payer(string Email, string? Locale, string? PromoCode);

/// <param name="Id">The name of the payment at the provider. Missing for test payments.</param>
public sealed record StartedCheckout(string? Id, Uri Url);

public interface IPaymentNotificationReader
{
    NotificationResult Read(string body, string? timestamp, string? signature);
}

public enum NotificationStatus
{
    Unauthenticated,
    Malformed,
    Accepted,
}

/// <summary>An accepted but irrelevant event has no notification.</summary>
public sealed record NotificationResult(NotificationStatus Status, GatewayNotification? Notification = null);

public abstract record GatewayNotification;

/// <param name="Refund">Missing when the notification says that the order is paid.</param>
/// <param name="Subscription">Missing for a single purchase.</param>
public sealed record PaymentNotification(
    Guid OrderId, Guid UserId, string PlanCode, OrderRefund? Refund, PaidSubscription? Subscription) : GatewayNotification;

/// <param name="PaidUntil">Missing when the notification is about a refund.</param>
public sealed record PaidSubscription(Guid? Id, Guid PaymentId, DateTimeOffset? PaidAt, DateTimeOffset? PaidUntil);

public sealed record CancellationNotification(Guid SubscriptionId) : GatewayNotification;

/// <param name="TotalAmount">All money returned for the order so far. Missing when it was returned completely.</param>
public sealed record OrderRefund(Guid Id, decimal? TotalAmount);

/// <summary>A payment system.</summary>
public interface IPaymentProvider
{
    /// <summary>Orders are confirmed by the buyer, without money.</summary>
    bool IsTest { get; }

    /// <summary>Prices by plan, see <see cref="TokenPackage.PlanIn"/>. Null when the prices from the settings are used.</summary>
    Task<IReadOnlyDictionary<string, PackagePrice>?> GetPricesAsync(CancellationToken ct);

    /// <summary>Returns the page where the card is entered.</summary>
    /// <param name="planCode">The package in the currency of the order.</param>
    Task<StartedCheckout> StartAsync(PaymentOrder order, string planCode, Payer payer, Uri returnUrl, CancellationToken ct);

    Task<OrderState> GetStateAsync(PaymentOrder order, CancellationToken ct);

    /// <summary>Stops the payments. Succeeds also when they have been stopped before.</summary>
    Task CancelSubscriptionAsync(Guid id, CancellationToken ct);
}
