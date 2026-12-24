using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Payments;

/// <summary>Takes payments through a separate payment gateway, see docs/payments.md.</summary>
internal sealed class GatewayPaymentProvider(
    IHttpClientFactory clients, IMemoryCache cache, ILogger<GatewayPaymentProvider> logger) : IPaymentProvider
{
    public const string ClientName = "payment-gateway";
    private const string PricesKey = "payment-gateway-prices";

    /// <summary>The same code in the answers of the gateway and of this API.</summary>
    private const string EmailRefused = "email_refused";
    private static readonly TimeSpan PricesLifetime = TimeSpan.FromMinutes(1);

    /// <summary>The last known prices, for the time when the gateway does not answer.</summary>
    private volatile IReadOnlyDictionary<string, PackagePrice>? _lastPrices;

    public bool IsTest => false;

    public async Task<IReadOnlyDictionary<string, PackagePrice>?> GetPricesAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(PricesKey, out IReadOnlyDictionary<string, PackagePrice>? known))
        {
            return known;
        }

        try
        {
            var plans = await SendAsync<PlanList>(new HttpRequestMessage(HttpMethod.Get, "v1/plans"), ct);
            _lastPrices = plans.Items.ToDictionary(p => p.Code, p => new PackagePrice(p.Price, p.Currency));
        }
        catch (AppException) when (_lastPrices is not null)
        {
            // Better than an empty page. A purchase still needs the gateway, and the gateway decides what to charge.
        }

        return cache.Set(PricesKey, _lastPrices, PricesLifetime);
    }

    public async Task<StartedCheckout> StartAsync(PaymentOrder order, Payer payer, Uri returnUrl, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "v1/checkouts")
        {
            Content = JsonContent.Create(new
            {
                externalUserId = order.UserId,
                email = payer.Email,
                returnUrl,
                planCode = order.PackageId,
                reference = order.Id,
                locale = payer.Locale,
                direct = true,
            }),
        };
        request.Headers.Add("Idempotency-Key", order.Id.ToString());
        var checkout = await SendAsync<CheckoutAnswer>(request, ct);
        return new StartedCheckout(checkout.Id, checkout.Url);
    }

    public async Task<OrderState> GetStateAsync(PaymentOrder order, CancellationToken ct)
    {
        if (order.CheckoutId is null)
        {
            return OrderState.Pending;
        }

        var checkout = await SendAsync<CheckoutAnswer>(
            new HttpRequestMessage(HttpMethod.Get, $"v1/checkouts/{Uri.EscapeDataString(order.CheckoutId)}"), ct);
        return checkout switch
        {
            { Status: "paid" } => OrderState.Paid,
            { PaymentStatus: "failed" } => OrderState.Refused,
            _ => OrderState.Pending,
        };
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken ct)
    {
        using (request)
        {
            try
            {
                using var response = await clients.CreateClient(ClientName).SendAsync(request, ct);
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<T>(ct) ?? throw new JsonException("Empty answer.");
                }

                var answer = await response.Content.ReadAsStringAsync(ct);
                if (response.StatusCode == HttpStatusCode.BadRequest && ReadCode(answer) == EmailRefused)
                {
                    throw AppException.Validation(EmailRefused, "The payment system does not accept this email.");
                }

                logger.LogError(
                    "The payment gateway answered {Status} to {Method} {Path}: {Answer}", (int)response.StatusCode,
                    request.Method, request.RequestUri, answer);
            }
            catch (Exception exception) when (exception is HttpRequestException or JsonException
                || (exception is OperationCanceledException && !ct.IsCancellationRequested))
            {
                logger.LogError(exception, "The payment gateway did not answer to {Path}", request.RequestUri);
            }
        }

        throw new AppException(ErrorKind.Unavailable, "service_unavailable", "The payment gateway is unavailable.");
    }

    private static string? ReadCode(string answer) =>
        JsonSerializer.Deserialize<Problem>(answer, JsonSerializerOptions.Web)?.Code;

    private sealed record Problem(string? Code);

    private sealed record PlanList(IReadOnlyList<Plan> Items);

    private sealed record Plan(string Code, decimal Price, string Currency);

    private sealed record CheckoutAnswer(string Id, Uri Url, string Status, string? PaymentStatus);
}
