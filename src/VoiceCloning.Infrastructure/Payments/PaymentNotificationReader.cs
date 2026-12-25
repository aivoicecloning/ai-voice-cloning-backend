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
        var data = message.Data;
        if (message.Type == "subscription.canceled")
        {
            return new CancellationNotification(data?.SubscriptionId ?? throw new JsonException("No subscription."));
        }

        if (message.Type is not ("payment.succeeded" or "payment.refunded" or "payment.disputed"))
        {
            return null;
        }

        if (data?.Reference is not { } reference)
        {
            throw new JsonException("No reference.");
        }

        OrderRefund? refund = message.Type switch
        {
            "payment.refunded" => new OrderRefund(message.Id, data.IsFull ? null : data.TotalRefunded),
            "payment.disputed" => new OrderRefund(message.Id, null),
            _ => null,
        };
        var subscription = data is { SubscriptionId: { } id, PaymentId: { } paymentId }
            ? new PaidSubscription(id, paymentId, data.PaidAt, data.PeriodEnd)
            : null;
        return new PaymentNotification(
            reference, data.ExternalUserId, data.PlanCode ?? "", refund, subscription);
    }

    private sealed record Message(Guid Id, string Type, MessageData? Data);

    private sealed record MessageData(
        Guid? Reference, Guid ExternalUserId, string? PlanCode, bool IsFull, decimal? TotalRefunded, Guid? SubscriptionId,
        Guid? PaymentId, DateTimeOffset? PaidAt, DateTimeOffset? PeriodEnd);
}
