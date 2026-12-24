namespace VoiceCloning.Application.Billing;

public sealed class BillingOptions
{
    public const string Section = "Billing";

    public int SignUpBonus { get; init; } = 300;

    /// <summary>Lets orders be confirmed without money. Must stay off wherever real customers can sign in.</summary>
    public bool TestPaymentsEnabled { get; init; }

    /// <summary>For those who have not paid.</summary>
    public PlanLimits FreeLimits { get; init; } = new();

    public IReadOnlyList<TokenPackage> Packages { get; init; } = [];
}

public sealed record TokenPackage
{
    public required string Id { get; init; }
    /// <summary>Every month for a subscription.</summary>
    public required int Tokens { get; init; }
    public required decimal Price { get; init; }
    public required string Currency { get; init; }

    /// <summary>
    /// By currency. The settings list only the other currencies, buyers get <see cref="Currency"/> here as well.
    /// </summary>
    public IReadOnlyDictionary<string, decimal> Prices { get; init; } = new Dictionary<string, decimal>();

    /// <summary>For how many months one payment pays. Zero for tokens that are bought once and do not expire.</summary>
    public int Months { get; init; }

    public bool AcceptsPromo { get; init; }

    public PlanLimits Limits { get; init; } = new();

    /// <summary>A price in another currency is a plan of its own at the payment provider, such as "payg-eur".</summary>
    public static string PlanIn(string currency, string packageId) => $"{packageId}-{currency.ToLowerInvariant()}";
}
