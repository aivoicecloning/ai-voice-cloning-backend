using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Billing;

public interface IPlanService
{
    Task<PlanLimits> GetLimitsAsync(Guid userId, CancellationToken ct);
    Task RequireSeveralTextsAsync(Guid userId, CancellationToken ct);
}
