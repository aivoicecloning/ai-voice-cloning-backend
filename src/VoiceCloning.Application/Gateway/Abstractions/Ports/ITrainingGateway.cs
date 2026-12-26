namespace VoiceCloning.Application.Gateway;

public interface ITrainingGateway
{
    bool IsEnabled { get; }

    /// <summary>Returns the identifier of the training at the gateway.</summary>
    Task<string> StartTrainingAsync(TrainingRequest request, CancellationToken ct);
    Task<TrainingStatus> GetTrainingStatusAsync(string id, CancellationToken ct);
    Task CancelTrainingAsync(string id, CancellationToken ct);
}
