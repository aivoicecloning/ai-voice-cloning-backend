using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public interface ISupportMailer
{
    /// <summary>False while no mailbox is set up. Messages wait until it is.</summary>
    bool IsReady { get; }

    Task SendAsync(SupportMessage message, CancellationToken ct);
}
