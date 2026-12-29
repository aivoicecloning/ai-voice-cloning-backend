namespace VoiceCloning.Domain.Billing;

public enum PaymentOrderStatus
{
    Pending,
    Paid,
}

public sealed class PaymentOrder
{
    public static readonly TimeSpan WithdrawalPeriod = TimeSpan.FromDays(16);

    private PaymentOrder() { }

    public PaymentOrder(Guid userId, string packageId, int tokens, int months, decimal price, string currency,
        OrderConsent consent, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
        PackageId = packageId;
        Tokens = tokens;
        Months = months;
        Price = price;
        Currency = currency;
        TermsVersion = consent.TermsVersion;
        Agreement = consent.Agreement;
        Email = consent.Email;
        Locale = consent.Locale;
        HasPromo = consent.HasPromo;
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

    /// <summary>The words next to the box the buyer has ticked, as they were shown.</summary>
    public string? Agreement { get; private set; }

    /// <summary>Where the confirmation of the purchase goes. Null for orders made before there was one.</summary>
    public string? Email { get; private set; }
    public string? Locale { get; private set; }

    /// <summary>The payment system has taken less than <see cref="Price"/>.</summary>
    public bool HasPromo { get; private set; }

    /// <summary>When the purchase was confirmed by email.</summary>
    public DateTimeOffset? ConfirmedAt { get; private set; }

    /// <summary>When the buyer has withdrawn from the contract, and what they have stated.</summary>
    public DateTimeOffset? WithdrawnAt { get; private set; }
    public string? WithdrawalName { get; private set; }
    public string? WithdrawalEmail { get; private set; }

    /// <summary>When the buyer was told by email that the withdrawal has arrived.</summary>
    public DateTimeOffset? WithdrawalConfirmedAt { get; private set; }

    public PaymentOrderStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>The name of the payment at the payment provider. Test payments do not have it.</summary>
    public string? CheckoutId { get; private set; }

    /// <summary>For how many tokens the money has been returned, including those that had been spent already.</summary>
    public int RefundedTokens { get; private set; }

    public void StartCheckout(string? checkoutId) => CheckoutId = checkoutId;

    /// <summary>The day of the payment does not count, and the last day counts to its end in every time zone.</summary>
    public bool CanWithdraw(DateTimeOffset now) =>
        Status == PaymentOrderStatus.Paid && WithdrawnAt is null && now < PaidAt + WithdrawalPeriod;

    public void Withdraw(string name, string email, DateTimeOffset now)
    {
        WithdrawnAt = now;
        WithdrawalName = name;
        WithdrawalEmail = email;
    }

    public void MarkConfirmed(DateTimeOffset now) => ConfirmedAt = now;

    public void MarkWithdrawalConfirmed(DateTimeOffset now) => WithdrawalConfirmedAt = now;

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
