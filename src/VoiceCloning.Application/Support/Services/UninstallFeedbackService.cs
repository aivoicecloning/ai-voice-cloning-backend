using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

internal sealed class UninstallFeedbackService(IUninstallFeedbackRepository feedback, IUnitOfWork unitOfWork, TimeProvider clock)
    : IUninstallFeedbackService
{
    private const int MaxTextLength = 2000;
    private const int Shown = 200;

    public async Task SendAsync(string text, string? locale, CancellationToken ct)
    {
        text = text.Trim();
        if (text.Length is 0 or > MaxTextLength)
        {
            throw AppException.Validation("message_invalid", "A text of up to 2000 characters is needed.");
        }

        feedback.Add(new UninstallFeedback(text, locale, clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
    }

    public Task<IReadOnlyList<UninstallFeedback>> ListAsync(CancellationToken ct) => feedback.ListNewestAsync(Shown, ct);
}
