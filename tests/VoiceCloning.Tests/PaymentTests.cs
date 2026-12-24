using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Tests;

/// <summary>The API connected to a payment gateway, which is replaced by <see cref="FakePaymentGateway"/>.</summary>
public sealed class PaidApiFactory : ApiFactory
{
    public const string SigningSecret = "signing-secret";

    internal FakePaymentGateway Payments { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("PaymentGateway:BaseUrl", "https://payments.test");
        builder.UseSetting("PaymentGateway:ApiKey", "api-key");
        builder.UseSetting("PaymentGateway:SigningSecret", SigningSecret);
        builder.ConfigureServices(services =>
            services.AddHttpClient("payment-gateway").ConfigurePrimaryHttpMessageHandler(() => Payments));
    }
}

internal sealed class FakePaymentGateway : HttpMessageHandler
{
    public const string RefusedEmail = "seller@example.com";

    private readonly ConcurrentDictionary<string, (string Status, string PaymentStatus)> _checkouts = new();

    /// <summary>The bodies of all requests to pay, by the order.</summary>
    public ConcurrentDictionary<string, JsonNode> Requests { get; } = new();

    public void SetState(string orderId, string status, string paymentStatus) =>
        _checkouts[orderId] = (status, paymentStatus);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Assert.Equal("Bearer api-key", request.Headers.Authorization!.ToString());
        var path = request.RequestUri!.AbsolutePath;
        if (path == "/v1/plans")
        {
            return Answer(new
            {
                items = new[]
                {
                    new { code = "start", price = 6.50, currency = "EUR" },
                    new { code = "studio", price = 70.00, currency = "EUR" },
                    new { code = "unknown-here", price = 1.00, currency = "EUR" },
                },
            });
        }

        if (request.Method == HttpMethod.Post)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
            if (body["email"]!.GetValue<string>() == RefusedEmail)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = JsonContent.Create(new { code = "email_refused" }) };
            }

            var order = body["reference"]!.GetValue<string>();
            Assert.Equal(order, request.Headers.GetValues("Idempotency-Key").Single());
            Requests[order] = body;
            SetState(order, "open", "pending");
            return ToAnswer(order);
        }

        return ToAnswer(path.Split('/').Last());
    }

    private HttpResponseMessage ToAnswer(string order) => Answer(new
    {
        id = order, url = $"https://card.test/{order}", status = _checkouts[order].Status,
        paymentStatus = _checkouts[order].PaymentStatus,
    });

    private static HttpResponseMessage Answer(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
}

public sealed class PaymentTests(PaidApiFactory factory) : IClassFixture<PaidApiFactory>
{
    private const int SignUpBonus = 3000;
    private const int StartTokens = 50_000;

    [Fact]
    public async Task Prices_come_from_the_gateway_and_tokens_from_the_settings()
    {
        var packages = (await ApiClient.ReadAsync(await factory.CreateClient().GetAsync("api/billing/packages"))).AsArray();

        Assert.Equal(
            [("start", StartTokens, 6.50m, "EUR"), ("studio", 1_000_000, 70m, "EUR")],
            packages.Select(p => (p!["id"]!.GetValue<string>(), p["tokens"]!.GetValue<int>(),
                p["price"]!.GetValue<decimal>(), p["currency"]!.GetValue<string>())));
    }

    [Fact]
    public async Task Nobody_pays_without_signing_in()
    {
        var stranger = new ApiClient(factory);
        await ApiClient.AssertErrorAsync(await OrderAsync(stranger), 401, "sign_in_required");

        await stranger.StartSessionAsync();
        await ApiClient.AssertErrorAsync(await OrderAsync(stranger), 401, "sign_in_required");

        // A made-up session is not a session.
        var forger = factory.CreateClient();
        forger.DefaultRequestHeaders.Add("Cookie", "session=" + Convert.ToBase64String(new byte[64]));
        var body = new { packageId = "start", returnPath = "/app", email = "forger@example.com" };
        await ApiClient.AssertErrorAsync(await forger.PostAsJsonAsync("api/billing/orders", body), 401, "sign_in_required");
    }

    [Fact]
    public async Task Buyer_and_price_cannot_be_chosen_by_the_request()
    {
        var (client, _) = await SignInAsync();
        var body = new
        {
            packageId = "start", returnPath = "/ru/app?project=1", locale = "ru",
            userId = Guid.NewGuid(), price = 0.01, tokens = 999_999_999,
        };
        var answer = await ApiClient.ReadAsync(await client.Http.PostAsJsonAsync("api/billing/orders", body));

        var order = answer["orderId"]!.GetValue<string>();
        Assert.Equal($"https://card.test/{order}", answer["url"]!.GetValue<string>());
        var request = factory.Payments.Requests[order];
        Assert.EndsWith("@example.com", request["email"]!.GetValue<string>());
        Assert.Equal(("start", "ru", true), (request["planCode"]!.GetValue<string>(), request["locale"]!.GetValue<string>(), request["direct"]!.GetValue<bool>()));
        Assert.Equal($"http://localhost/ru/app?project=1&order={order}", request["returnUrl"]!.GetValue<string>());
        Assert.Null(request["price"]);
    }

    [Theory]
    [InlineData("https://evil.example/app")]
    [InlineData("//evil.example/app")]
    public async Task Buyer_returns_only_to_this_site(string returnPath)
    {
        var (client, _) = await SignInAsync();
        await ApiClient.AssertErrorAsync(await OrderAsync(client, returnPath: returnPath), 400, "return_path_invalid");
    }

    [Fact]
    public async Task Account_without_an_email_is_asked_for_one()
    {
        var client = new ApiClient(factory);
        await client.SignInWithTelegramAsync(Random.Shared.NextInt64(1, long.MaxValue));

        await ApiClient.AssertErrorAsync(await OrderAsync(client), 400, "email_invalid");
        await ApiClient.AssertErrorAsync(await OrderAsync(client, email: "not an email"), 400, "email_invalid");
        var order = (await ApiClient.ReadAsync(await OrderAsync(client, email: " me@example.com ")))["orderId"]!.GetValue<string>();

        Assert.Equal("me@example.com", factory.Payments.Requests[order]["email"]!.GetValue<string>());
    }

    [Fact]
    public async Task Refused_email_can_be_replaced_with_another_one()
    {
        var (client, _) = await SignInAsync();

        await ApiClient.AssertErrorAsync(await OrderAsync(client, email: FakePaymentGateway.RefusedEmail), 400, "email_refused");
        var order = (await ApiClient.ReadAsync(await OrderAsync(client, email: "other@example.com")))["orderId"]!.GetValue<string>();

        Assert.Equal("other@example.com", factory.Payments.Requests[order]["email"]!.GetValue<string>());
    }

    [Fact]
    public async Task Coming_back_from_the_payment_page_credits_the_tokens_once()
    {
        var (client, user) = await SignInAsync();
        var order = await CreateOrderAsync(client);
        // The address may say anything: only the gateway is believed.
        Assert.Equal("pending", await StateAsync(client, $"{order}?status=success"));
        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());

        factory.Payments.SetState(order, "open", "failed");
        Assert.Equal("refused", await StateAsync(client, order));

        factory.Payments.SetState(order, "paid", "succeeded");
        Assert.All(await Task.WhenAll(StateAsync(client, order), StateAsync(client, order)), s => Assert.Equal("paid", s));
        Assert.Equal(HttpStatusCode.NoContent, await NotifyAsync("payment.succeeded", order, user));
        Assert.Equal(SignUpBonus + StartTokens, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Notification_credits_the_tokens_when_the_buyer_does_not_come_back()
    {
        var (client, user) = await SignInAsync();
        var order = await CreateOrderAsync(client);

        Assert.All(
            await Task.WhenAll(NotifyAsync("payment.succeeded", order, user), NotifyAsync("payment.succeeded", order, user)),
            status => Assert.Equal(HttpStatusCode.NoContent, status));

        Assert.Equal(SignUpBonus + StartTokens, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Forged_notification_changes_nothing()
    {
        var (client, user) = await SignInAsync();
        var order = await CreateOrderAsync(client);
        var hourAgo = DateTimeOffset.UtcNow.AddHours(-1);

        Assert.Equal(HttpStatusCode.Unauthorized, await NotifyAsync("payment.succeeded", order, user, secret: "guess"));
        Assert.Equal(HttpStatusCode.Unauthorized, await NotifyAsync("payment.succeeded", order, user, secret: ""));
        Assert.Equal(HttpStatusCode.Unauthorized, await NotifyAsync("payment.succeeded", order, user, at: hourAgo));
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsJsonAsync(
            "api/billing/notifications", new { type = "payment.succeeded" })).StatusCode);
        // Signed, but about somebody else or another package.
        Assert.Equal(HttpStatusCode.NotFound, await NotifyAsync("payment.succeeded", order, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.NotFound, await NotifyAsync("payment.succeeded", order, user, package: "studio"));

        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Order_is_visible_only_to_its_buyer_and_cannot_be_confirmed_without_money()
    {
        var (client, _) = await SignInAsync();
        var (stranger, _) = await SignInAsync();
        var order = await CreateOrderAsync(client);

        await ApiClient.AssertErrorAsync(await stranger.Http.GetAsync($"api/billing/orders/{order}"), 404, "not_found");
        await ApiClient.AssertErrorAsync(await client.Http.PostAsync($"api/billing/orders/{order}/test-payment", null), 404, "not_found");
        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Refund_takes_the_tokens_back_once()
    {
        var (client, user) = await SignInAsync();
        var order = await CreateOrderAsync(client);
        Assert.Equal(HttpStatusCode.Conflict, await NotifyAsync("payment.refunded", order, user, isFull: true));
        await NotifyAsync("payment.succeeded", order, user);

        // Half of the money, then everything, then a dispute about the same payment.
        await NotifyAsync("payment.refunded", order, user, totalRefunded: 3.25m);
        Assert.Equal(SignUpBonus + StartTokens / 2, await client.GetBalanceAsync());
        await Task.WhenAll(
            NotifyAsync("payment.refunded", order, user, isFull: true, totalRefunded: 6.50m),
            NotifyAsync("payment.disputed", order, user));

        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Refund_of_spent_tokens_does_not_make_the_balance_negative()
    {
        var (client, user) = await SignInAsync();
        var order = await CreateOrderAsync(client);
        await NotifyAsync("payment.succeeded", order, user);
        var voice = await client.CreateVoiceAsync();
        await ApiClient.ReadAsync(await client.CreateSpeechAsync(voice, new string('a', 4000)));

        await NotifyAsync("payment.refunded", order, user, isFull: true);

        Assert.Equal(0, await client.GetBalanceAsync());
    }

    private async Task<(ApiClient Client, string UserId)> SignInAsync()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        // The identifier is not shown to people, so it is read from a request to pay.
        var order = await CreateOrderAsync(client);
        return (client, factory.Payments.Requests[order]["externalUserId"]!.GetValue<string>());
    }

    private static Task<HttpResponseMessage> OrderAsync(ApiClient client, string returnPath = "/app", string? email = null) =>
        client.Http.PostAsJsonAsync("api/billing/orders", new { packageId = "start", returnPath, email });

    private static async Task<string> CreateOrderAsync(ApiClient client) =>
        (await ApiClient.ReadAsync(await OrderAsync(client)))["orderId"]!.GetValue<string>();

    private static async Task<string> StateAsync(ApiClient client, string order) =>
        (await ApiClient.ReadAsync(await client.Http.GetAsync($"api/billing/orders/{order}")))["state"]!.GetValue<string>();

    private async Task<HttpStatusCode> NotifyAsync(
        string type, string order, string user, string package = "start", bool isFull = false, decimal? totalRefunded = null,
        string secret = PaidApiFactory.SigningSecret, DateTimeOffset? at = null)
    {
        var data = new { externalUserId = user, reference = order, planCode = package, isFull, totalRefunded };
        var body = JsonSerializer.Serialize(new { id = Guid.NewGuid(), type, data });
        var timestamp = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds().ToString();
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{body}"));
        var request = new HttpRequestMessage(HttpMethod.Post, "api/billing/notifications")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-Gateway-Timestamp", timestamp);
        request.Headers.Add("X-Gateway-Signature", "v1=" + Convert.ToHexStringLower(hash));
        return (await factory.CreateClient().SendAsync(request)).StatusCode;
    }
}
