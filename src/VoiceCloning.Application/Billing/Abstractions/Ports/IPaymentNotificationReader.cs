namespace VoiceCloning.Application.Billing;

public interface IPaymentNotificationReader
{
    NotificationResult Read(string body, string? timestamp, string? signature);
}
