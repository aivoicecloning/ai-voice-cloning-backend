using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Billing;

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

    public async Task RequireApiAsync(Guid userId, CancellationToken ct)
    {
        if (!(await GetLimitsAsync(userId, ct)).Api)
        {
            throw new AppException(
                ErrorKind.PaymentRequired, "api_plan_required", "The REST API and MCP are available with a paid plan.");
        }
    }
}
