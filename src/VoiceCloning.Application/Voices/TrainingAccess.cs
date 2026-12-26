using VoiceCloning.Application.Billing;

namespace VoiceCloning.Application.Voices;

public sealed record TrainingAccess(bool Included, IReadOnlyList<Guid> ActiveVoiceIds);

public interface ITrainingAccessReader
{
    Task<TrainingAccess> GetAsync(Guid userId, CancellationToken ct);
}

internal sealed class TrainingAccessReader(IPlanService plans, IVoiceTrainingRepository trainings) : ITrainingAccessReader
{
    public async Task<TrainingAccess> GetAsync(Guid userId, CancellationToken ct)
    {
        // After expiry the owner can still follow or cancel an unfinished job.
        var included = (await plans.GetLimitsAsync(userId, ct)).Trainings > 0;
        return new TrainingAccess(included, await trainings.ActiveVoiceIdsAsync(userId, ct));
    }
}
