namespace VoiceCloning.Domain.Billing;

public enum PaymentOrderStatus
{
    Pending,
    Paid,
}

public sealed class PaymentOrder
{
    private PaymentOrder() { }

    public PaymentOrder(Guid userId, string packageId, int tokens, decimal price, string currency, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
        PackageId = packageId;
        Tokens = tokens;
        Price = price;
        Currency = currency;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string PackageId { get; private set; } = "";
    public int Tokens { get; private set; }
    public decimal Price { get; private set; }
    public string Currency { get; private set; } = "";
    public PaymentOrderStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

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
