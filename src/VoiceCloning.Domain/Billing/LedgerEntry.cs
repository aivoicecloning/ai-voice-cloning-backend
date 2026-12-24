namespace VoiceCloning.Domain.Billing;

public enum LedgerEntryType
{
    /// <summary>No longer granted, but older accounts have such entries.</summary>
    GuestBonus,
    SignUpBonus,
    Purchase,
    PurchaseRefund,
    SpeechCharge,
    SpeechRefund,
}

/// <summary>
/// One balance change. Type and reference are unique together, so repeating an operation never moves tokens twice.
/// </summary>
public sealed class LedgerEntry
{
    private LedgerEntry() { }

    public LedgerEntry(Guid userId, LedgerEntryType type, Guid referenceId, int amount, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
        Type = type;
        ReferenceId = referenceId;
        Amount = amount;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public LedgerEntryType Type { get; private set; }
    public Guid ReferenceId { get; private set; }
    public int Amount { get; private set; }
    /// <summary>The part that was taken from subscriptions or returned to them. Not included in <see cref="Amount"/>.</summary>
    public int SubscriptionAmount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
