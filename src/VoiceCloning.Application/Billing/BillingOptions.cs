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
