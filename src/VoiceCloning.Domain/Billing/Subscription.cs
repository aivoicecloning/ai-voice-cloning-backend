namespace VoiceCloning.Domain.Billing;

/// <summary>
/// Gives the same number of tokens every month while it is paid. What is left at the end of a month is lost.
/// Months are counted when somebody looks, so nothing has to run on the first day of a month.
/// </summary>
public sealed class Subscription
{
    private Subscription() { }

    /// <param name="id">The name of the subscription at the payment gateway.</param>
    public Subscription(Guid id, Guid userId, string packageId, int monthlyTokens, SubscriptionPayment payment)
    {
        Id = id;
        UserId = userId;
        PackageId = packageId;
        MonthlyTokens = monthlyTokens;
        Pay(payment);
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string PackageId { get; private set; } = "";
    public int MonthlyTokens { get; private set; }

    /// <summary>The last payment and the time it has paid for: a month or a year.</summary>
    public Guid PaymentId { get; private set; }
    public DateTimeOffset PeriodStart { get; private set; }
    public DateTimeOffset PeriodEnd { get; private set; }
    public int PeriodMonths { get; private set; }

    /// <summary>The month that <see cref="TokensLeft"/> is about.</summary>
    public DateTimeOffset MonthStart { get; private set; }
    public int TokensLeft { get; private set; }

    /// <summary>It will not be paid again, but works until the end of the paid time.</summary>
    public DateTimeOffset? CanceledAt { get; private set; }

    public bool IsActive(DateTimeOffset now) => now < PeriodEnd;

    public int GetTokens(DateTimeOffset now) =>
        !IsActive(now) ? 0 : MonthStart == FindMonth(now) ? TokensLeft : MonthlyTokens;

    /// <summary>When the tokens become full again without another payment. Null in the last paid month.</summary>
    public DateTimeOffset? GetNextMonth(DateTimeOffset now)
    {
        var index = FindMonthIndex(now) + 1;
        return index < PeriodMonths ? PeriodStart.AddMonths(index) : null;
    }

    /// <summary>A repeated or late notification about an earlier payment changes nothing.</summary>
    public void Pay(SubscriptionPayment payment)
    {
        if (payment.Id == PaymentId || payment.PaidAt <= PeriodStart)
        {
            return;
        }

        PaymentId = payment.Id;
        PeriodStart = payment.PaidAt;
        PeriodEnd = payment.PaidUntil;
        PeriodMonths = payment.Months;
        MonthStart = payment.PaidAt;
        TokensLeft = MonthlyTokens;
    }

    /// <returns>How many tokens were taken, not more than there are.</returns>
    public int Take(int tokens, DateTimeOffset now)
    {
        var available = GetTokens(now);
        var taken = Math.Min(tokens, available);
        SetTokens(available - taken, now);
        return taken;
    }

    /// <summary>Tokens taken in an earlier month are not returned: the new month has started with all of them.</summary>
    /// <returns>How many tokens were returned.</returns>
    public int Return(int tokens, DateTimeOffset takenAt, DateTimeOffset now)
    {
        if (!IsActive(now) || takenAt < FindMonth(now))
        {
            return 0;
        }

        var available = GetTokens(now);
        var returned = Math.Min(tokens, MonthlyTokens - available);
        SetTokens(available + returned, now);
        return returned;
    }

    public void Cancel(DateTimeOffset now) => CanceledAt ??= now;

    /// <summary>The money for the current period has been returned.</summary>
    public void EndNow(DateTimeOffset now)
    {
        Cancel(now);
        PeriodEnd = PeriodEnd < now ? PeriodEnd : now;
    }

    private void SetTokens(int tokens, DateTimeOffset now)
    {
        if (IsActive(now))
        {
            MonthStart = FindMonth(now);
            TokensLeft = tokens;
        }
    }

    private DateTimeOffset FindMonth(DateTimeOffset now) => PeriodStart.AddMonths(FindMonthIndex(now));

    /// <summary>Counted from the payment and not from the previous month, so that the 31st does not turn into the 28th.</summary>
    private int FindMonthIndex(DateTimeOffset now)
    {
        var index = 0;
        while (index + 1 < PeriodMonths && PeriodStart.AddMonths(index + 1) <= now)
        {
            index++;
        }

        return index;
    }
}

/// <param name="Months">For how many months it pays.</param>
public sealed record SubscriptionPayment(Guid Id, DateTimeOffset PaidAt, DateTimeOffset PaidUntil, int Months);
