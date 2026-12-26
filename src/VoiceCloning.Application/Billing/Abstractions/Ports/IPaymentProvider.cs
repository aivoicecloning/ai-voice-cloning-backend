using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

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
