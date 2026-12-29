namespace VoiceCloning.Application.Billing;

public interface IPlanService
{
    Task<PlanLimits> GetLimitsAsync(Guid userId, CancellationToken ct);
    Task RequireSeveralTextsAsync(Guid userId, CancellationToken ct);
    Task RequireApiAsync(Guid userId, CancellationToken ct);
}
