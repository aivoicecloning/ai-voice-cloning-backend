namespace VoiceCloning.Domain.Billing;

public enum PaymentOrderStatus
{
    Pending,
    Paid,
}

public sealed class PaymentOrder
{
    private PaymentOrder() { }

    public PaymentOrder(Guid userId, string packageId, int tokens, int months, decimal price, string currency,
        string? termsVersion, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
        PackageId = packageId;
        Tokens = tokens;
        Months = months;
        Price = price;
        Currency = currency;
        TermsVersion = termsVersion;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string PackageId { get; private set; } = "";
    public int Tokens { get; private set; }
    /// <summary>For how many months one payment pays. Zero for a single purchase.</summary>
    public int Months { get; private set; }
    public decimal Price { get; private set; }
    public string Currency { get; private set; } = "";
    /// <summary>
    /// The date of the terms and the refund policy the buyer has agreed to before paying. Null when it was not asked.
    /// </summary>
    public string? TermsVersion { get; private set; }

    public PaymentOrderStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>The name of the payment at the payment provider. Test payments do not have it.</summary>
    public string? CheckoutId { get; private set; }

    /// <summary>For how many tokens the money has been returned, including those that had been spent already.</summary>
    public int RefundedTokens { get; private set; }

    public void StartCheckout(string? checkoutId) => CheckoutId = checkoutId;

    public void MarkPaid(DateTimeOffset now)
    {
        if (Status == PaymentOrderStatus.Paid)
        {
            return;
        }

        Status = PaymentOrderStatus.Paid;
        PaidAt = now;
    }
}
