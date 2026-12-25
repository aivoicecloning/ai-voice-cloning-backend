using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;

namespace VoiceCloning.Infrastructure.Payments;

/// <summary>Checks who sent a notification and reads it. Anyone can call the address, only the gateway can sign.</summary>
internal sealed class PaymentNotificationReader(IOptions<PaymentGatewayOptions> options, TimeProvider clock)
    : IPaymentNotificationReader
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(5);

    public NotificationResult Read(string body, string? timestamp, string? signature)
    {
        if (!IsAuthentic(body, timestamp, signature))
        {
            return new(NotificationStatus.Unauthenticated);
        }

        try
        {
            return new(NotificationStatus.Accepted, Parse(body));
        }
        catch (JsonException)
        {
            return new(NotificationStatus.Malformed);
        }
    }

    private bool IsAuthentic(string body, string? timestamp, string? signature)
    {
        var secret = options.Value.SigningSecret;
        if (secret.Length == 0 || signature is null
            || !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || Math.Abs(clock.GetUtcNow().ToUnixTimeSeconds() - seconds) > MaxAge.TotalSeconds)
        {
            return false;
        }

        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{body}"));
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes($"v1={Convert.ToHexStringLower(hash)}"), Encoding.UTF8.GetBytes(signature));
    }

    /// <summary>Null for notifications that change nothing here, such as those about access.</summary>
    private static GatewayNotification? Parse(string body)
    {
        var message = JsonSerializer.Deserialize<Message>(body, JsonSerializerOptions.Web)
            ?? throw new JsonException("Missing notification.");
        OrderRefund? refund;
        switch (message.Type)
        {
            case "payment.succeeded":
                refund = null;
                break;
            case "payment.refunded":
                refund = new OrderRefund(message.Id, message.Data.IsFull ? null : message.Data.TotalRefunded);
                break;
            case "payment.disputed":
                // The bank has already taken the money.
                refund = new OrderRefund(message.Id, null);
                break;
            case "subscription.canceled":
                return new CancellationNotification(message.Data.SubscriptionId ?? throw new JsonException("No subscription."));
            default:
                return null;
        }

        var data = message.Data;
        var subscription = data is { SubscriptionId: { } id, PaymentId: { } paymentId }
            ? new PaidSubscription(id, paymentId, data.PaidAt, data.PeriodEnd)
            : null;
        return new PaymentNotification(
            data.Reference ?? throw new JsonException("No reference."), data.ExternalUserId, data.PlanCode ?? "", refund, subscription);
    }

    private sealed record Message(Guid Id, string Type, MessageData Data);

    private sealed record MessageData(
        Guid? Reference, Guid ExternalUserId, string? PlanCode, bool IsFull, decimal? TotalRefunded, Guid? SubscriptionId,
        Guid? PaymentId, DateTimeOffset? PaidAt, DateTimeOffset? PeriodEnd);
}
