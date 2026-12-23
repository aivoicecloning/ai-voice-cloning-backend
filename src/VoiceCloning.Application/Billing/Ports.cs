using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface IWalletRepository
{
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

    Task DeleteAsync(Guid userId, CancellationToken ct);
}

public enum LedgerResult
{
    Applied,
    AlreadyApplied,
    InsufficientFunds,
}

public interface IPaymentOrderRepository
{
    Task<PaymentOrder?> FindAsync(Guid id, CancellationToken ct);
    void Add(PaymentOrder order);
}

public sealed record PackagePrice(decimal Amount, string Currency);

public sealed record Payer(string Email, string? Locale);

/// <param name="Id">The name of the payment at the provider. Missing for test payments.</param>
public sealed record StartedCheckout(string? Id, Uri Url);

/// <param name="Refund">Missing when the notification says that the order is paid.</param>
public sealed record PaymentNotification(Guid OrderId, Guid UserId, string PackageId, OrderRefund? Refund);

/// <param name="TotalAmount">All money returned for the order so far. Missing when it was returned completely.</param>
public sealed record OrderRefund(Guid Id, decimal? TotalAmount);

/// <summary>A payment system.</summary>
public interface IPaymentProvider
{
    /// <summary>Orders are confirmed by the buyer, without money.</summary>
    bool IsTest { get; }

    /// <summary>Prices by package. Null when the prices from the settings are used.</summary>
    Task<IReadOnlyDictionary<string, PackagePrice>?> GetPricesAsync(CancellationToken ct);

    /// <summary>Returns the page where the card is entered.</summary>
    Task<StartedCheckout> StartAsync(PaymentOrder order, Payer payer, Uri returnUrl, CancellationToken ct);

    Task<OrderState> GetStateAsync(PaymentOrder order, CancellationToken ct);
}
