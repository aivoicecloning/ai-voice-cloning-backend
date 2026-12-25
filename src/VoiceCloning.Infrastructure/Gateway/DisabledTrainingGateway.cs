using VoiceCloning.Application.Gateway;

namespace VoiceCloning.Infrastructure.Gateway;

internal sealed class DisabledTrainingGateway : ITrainingGateway
{
    public bool IsEnabled => false;

    public Task<string> StartTrainingAsync(TrainingRequest request, CancellationToken ct) => throw NoTraining();

    public Task<TrainingStatus> GetTrainingStatusAsync(string id, CancellationToken ct) => throw NoTraining();

    public Task CancelTrainingAsync(string id, CancellationToken ct) => throw NoTraining();

    private static VoiceGatewayException NoTraining() =>
        new("training_unavailable", isTransient: true, "The stub cannot train voices.");
}
