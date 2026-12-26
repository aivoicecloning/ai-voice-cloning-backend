using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Billing;

public interface IPaymentNotificationHandler
{
    Task HandleAsync(GatewayNotification notification, CancellationToken ct);
}
