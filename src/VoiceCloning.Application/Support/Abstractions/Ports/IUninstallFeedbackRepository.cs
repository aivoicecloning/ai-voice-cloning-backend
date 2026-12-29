using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public interface IUninstallFeedbackRepository
{
    void Add(UninstallFeedback feedback);
    Task<IReadOnlyList<UninstallFeedback>> ListNewestAsync(int count, CancellationToken ct);
}
