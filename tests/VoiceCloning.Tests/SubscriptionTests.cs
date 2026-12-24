using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Tests;

public sealed class SubscriptionTests
{
    private const int Monthly = 700_000;
    private static readonly DateTimeOffset Start = new(2027, 1, 31, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Every_month_of_a_paid_year_starts_with_the_same_number_of_tokens()
    {
        var subscription = Create(12);
        subscription.Take(100_000, Start.AddDays(1));
        Assert.Equal(600_000, subscription.GetTokens(Start.AddDays(2)));

        // The 31st is the 28th in February and the 31st again in March.
        Assert.Equal(new DateTimeOffset(2027, 2, 28, 10, 0, 0, TimeSpan.Zero), subscription.GetNextMonth(Start));
        Assert.Equal(new DateTimeOffset(2027, 3, 31, 10, 0, 0, TimeSpan.Zero), subscription.GetNextMonth(Start.AddDays(40)));
        Assert.Equal(Monthly, subscription.GetTokens(Start.AddMonths(1)));
        Assert.Equal(Monthly, subscription.Take(Monthly + 5, Start.AddMonths(11)));
        Assert.Null(subscription.GetNextMonth(Start.AddMonths(11)));
        Assert.Equal(0, subscription.GetTokens(Start.AddMonths(12).AddSeconds(-1)));
        Assert.Equal(0, subscription.GetTokens(Start.AddMonths(12)));
    }

    [Fact]
    public void Tokens_of_an_earlier_month_are_not_returned()
    {
        var subscription = Create(12);
        subscription.Take(1000, Start.AddDays(1));
        Assert.Equal(1000, subscription.Return(1000, Start.AddDays(1), Start.AddDays(2)));
        subscription.Take(1000, Start.AddDays(3));

        var next = Start.AddMonths(1).AddDays(1);
        subscription.Take(50, next);
        Assert.Equal(0, subscription.Return(1000, Start.AddDays(3), next));
        Assert.Equal(Monthly - 50, subscription.GetTokens(next));
    }

    [Fact]
    public void Old_or_repeated_payment_does_not_fill_the_tokens()
    {
        var first = new SubscriptionPayment(Guid.NewGuid(), Start, Start.AddMonths(1), 1);
        var second = new SubscriptionPayment(Guid.NewGuid(), Start.AddMonths(1), Start.AddMonths(2), 1);
        var subscription = new Subscription(Guid.NewGuid(), Guid.NewGuid(), "studio-month", Monthly, first);
        subscription.Pay(second);
        var now = second.PaidAt.AddDays(1);
        subscription.Take(10, now);

        subscription.Pay(second);
        subscription.Pay(first);

        Assert.Equal((Monthly - 10, second.PaidUntil), (subscription.GetTokens(now), subscription.PeriodEnd));
    }

    private static Subscription Create(int months) => new(
        Guid.NewGuid(), Guid.NewGuid(), "studio-year", Monthly,
        new SubscriptionPayment(Guid.NewGuid(), Start, Start.AddMonths(months), months));
}
