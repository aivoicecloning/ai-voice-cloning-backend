using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechCapacityPolicy
{
    Task RequireFreeSlotAsync(Guid userId, CancellationToken ct);
}

internal sealed class SpeechCapacityPolicy(ISpeechJobRepository jobs, IPlanService plans) : ISpeechCapacityPolicy
{
    public async Task RequireFreeSlotAsync(Guid userId, CancellationToken ct)
    {
        if (await jobs.CountActiveAsync(userId, ct) >= (await plans.GetLimitsAsync(userId, ct)).ActiveJobs)
        {
            throw new AppException(ErrorKind.Conflict, "too_many_active_jobs", "Wait for the current recordings.");
        }
    }
}
