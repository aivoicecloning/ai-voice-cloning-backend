namespace VoiceCloning.Application.Billing;

public sealed class BillingOptions
{
    public const string Section = "Billing";

    public int GuestBonus { get; init; } = 500;
    public int SignUpBonus { get; init; } = 3000;

    /// <summary>Lets orders be confirmed without money. Must stay off wherever real customers can sign in.</summary>
    public bool TestPaymentsEnabled { get; init; }

    public IReadOnlyList<TokenPackage> Packages { get; init; } = [];
}

public sealed record TokenPackage
{
    public required string Id { get; init; }
    public required int Tokens { get; init; }
    public required decimal Price { get; init; }
    public required string Currency { get; init; }
}
