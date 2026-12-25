using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public interface ISupportMailer
{
    /// <summary>False while no mailbox is set up. Messages wait until it is.</summary>
    bool IsReady { get; }

    Task SendAsync(SupportMessage message, CancellationToken ct);
}

public interface ISupportNotifier : IBackgroundPass;

/// <summary>Tells the support by email about new messages. What could not be sent is sent on the next pass.</summary>
internal sealed class SupportNotifier(
    ISupportRepository messages, ISupportMailer mailer, IUnitOfWork unitOfWork, TimeProvider clock, ILogger<SupportNotifier> logger)
    : ISupportNotifier
{
    private const int BatchSize = 20;

    public async Task RunAsync(CancellationToken ct)
    {
        if (!mailer.IsReady)
        {
            return;
        }

        foreach (var message in await messages.ListUnannouncedAsync(BatchSize, ct))
        {
            await mailer.SendAsync(message, ct);
            message.MarkAnnounced(clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(ct);
            logger.LogInformation("Support was told about message {MessageId}", message.Id);
        }
    }
}
