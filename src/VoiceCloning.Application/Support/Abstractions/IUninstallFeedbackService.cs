using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public interface IUninstallFeedbackService
{
    Task SendAsync(string text, string? locale, CancellationToken ct);
    Task<IReadOnlyList<UninstallFeedback>> ListAsync(CancellationToken ct);
}
