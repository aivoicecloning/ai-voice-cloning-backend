namespace VoiceCloning.Infrastructure.Payments;

public sealed class PaymentGatewayOptions
{
    public const string Section = "PaymentGateway";

    /// <summary>When empty, nothing can be bought, except for test payments where they are enabled.</summary>
    public Uri? BaseUrl { get; init; }

    public string ApiKey { get; init; } = "";

    /// <summary>Proves that a notification was sent by the gateway.</summary>
    public string SigningSecret { get; init; } = "";

    public void Validate()
    {
        if (ApiKey.Length == 0 || SigningSecret.Length == 0)
        {
            throw new InvalidOperationException(
                "PaymentGateway__ApiKey and PaymentGateway__SigningSecret are needed together with PaymentGateway__BaseUrl.");
        }
    }
}
