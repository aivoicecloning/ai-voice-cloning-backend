namespace VoiceCloning.Application.Billing;

public interface IPaymentNotificationHandler
{
    Task HandleAsync(GatewayNotification notification, CancellationToken ct);
}
