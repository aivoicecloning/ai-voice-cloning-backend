using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Billing;

/// <summary>What a person may do besides spending tokens. The defaults are for those who have not paid.</summary>
public sealed record PlanLimits
{
    public int Voices { get; init; } = 2;

    /// <summary>With the default one.</summary>
    public int Projects { get; init; } = 3;

    /// <summary>How many recordings can be made at the same time.</summary>
    public int ActiveJobs { get; init; } = 1;

    /// <summary>Several texts can be voiced by one request.</summary>
    public bool SeveralTexts { get; init; }

    /// <summary>How many voices can be trained in 30 days.</summary>
    public int Trainings { get; init; }

    public PlanLimits Join(PlanLimits other) => new()
    {
        Voices = Math.Max(Voices, other.Voices),
        Projects = Math.Max(Projects, other.Projects),
        ActiveJobs = Math.Max(ActiveJobs, other.ActiveJobs),
        SeveralTexts = SeveralTexts || other.SeveralTexts,
        Trainings = Math.Max(Trainings, other.Trainings),
    };
}

public interface IPlanService
{
    Task<PlanLimits> GetLimitsAsync(Guid userId, CancellationToken ct);
    Task RequireSeveralTextsAsync(Guid userId, CancellationToken ct);
}

/// <summary>
/// Limits stop only something new from being added. What was made with a better plan stays when the plan is over.
/// </summary>
internal sealed class PlanService(
    ISubscriptionRepository subscriptions, IPaymentOrderRepository orders, IOptions<BillingOptions> options, TimeProvider clock)
    : IPlanService
{
    /// <summary>The best of everything that is paid. A single purchase counts for ever, unless it was refunded.</summary>
    public async Task<PlanLimits> GetLimitsAsync(Guid userId, CancellationToken ct)
    {
        var active = await subscriptions.GetActiveAsync(userId, clock.GetUtcNow(), ct);
        var bought = await orders.ListPurchasedPackagesAsync(userId, ct);
        var paid = active.Select(s => s.PackageId).Concat(bought).ToHashSet();
        return options.Value.Packages
            .Where(package => paid.Contains(package.Id))
            .Aggregate(options.Value.FreeLimits, (limits, package) => limits.Join(package.Limits));
    }

    public async Task RequireSeveralTextsAsync(Guid userId, CancellationToken ct)
    {
        if (!(await GetLimitsAsync(userId, ct)).SeveralTexts)
        {
            throw new AppException(
                ErrorKind.PaymentRequired, "paid_plan_required", "Several texts at once can be voiced with a paid plan.");
        }
    }
}
