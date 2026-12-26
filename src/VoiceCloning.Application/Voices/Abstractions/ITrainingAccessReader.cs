namespace VoiceCloning.Application.Voices;

public interface ITrainingAccessReader
{
    Task<TrainingAccess> GetAsync(Guid userId, CancellationToken ct);
}
