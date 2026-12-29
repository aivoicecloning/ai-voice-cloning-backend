using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Infrastructure.Persistence;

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
    public const string RefusedPromo = "EXPIRED";

    public bool IsDown { get; set; }
    public ConcurrentBag<string> Canceled { get; } = [];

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
                    new { code = "payg", price = 6.50, currency = "EUR", periodicity = "one_time", allowsPromo = false },
                    new { code = "studio-month", price = 40.00, currency = "EUR", periodicity = "monthly", allowsPromo = true },
                    new { code = "studio-year", price = 336.00, currency = "EUR", periodicity = "year", allowsPromo = true },
                    new { code = "payg-rub", price = 600.00, currency = "RUB", periodicity = "one_time", allowsPromo = false },
                    // Neither the period nor the code is right.
                    new { code = "studio-year-rub", price = 1.00, currency = "RUB", periodicity = "monthly", allowsPromo = true },
                    new { code = "payg-usd", price = 1.00, currency = "GBP", periodicity = "one_time", allowsPromo = false },
                    // Sold for another period than the page says.
                    new { code = "start-year", price = 5.00, currency = "EUR", periodicity = "monthly", allowsPromo = false },
                    new { code = "unknown-here", price = 1.00, currency = "EUR", periodicity = "one_time", allowsPromo = false },
                },
            });
        }

        if (path.EndsWith("/cancel"))
        {
            if (IsDown)
            {
                return new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = JsonContent.Create(new { code = "provider_rejected" }) };
            }

            var id = path.Split('/')[^2];
            Canceled.Add(id);
            return Answer(new { id });
        }

        if (request.Method == HttpMethod.Post)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
            if (body["email"]!.GetValue<string>() == RefusedEmail)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = JsonContent.Create(new { code = "email_refused" }) };
            }

            if (body["promoCode"]?.GetValue<string>() == RefusedPromo)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = JsonContent.Create(new { code = "promo_refused" }) };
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
    private const int StartTokens = 1_000_000;
    private const int MonthlyTokens = 700_000;

    [Fact]
    public async Task Prices_come_from_the_gateway_and_tokens_from_the_settings()
    {
        var packages = (await ApiClient.ReadAsync(await factory.CreateClient().GetAsync("api/billing/packages"))).AsArray();

        Assert.Equal(
            [
                ("studio-month", MonthlyTokens, 1, 40m, true), ("studio-year", MonthlyTokens, 12, 336m, true),
                ("payg", StartTokens, 0, 6.50m, false),
            ],
            packages.Select(p => (p!["id"]!.GetValue<string>(), p["tokens"]!.GetValue<int>(), p["months"]!.GetValue<int>(),
                p["price"]!.GetValue<decimal>(), p["acceptsPromo"]!.GetValue<bool>())));
    }

    [Fact]
    public async Task Prices_in_other_currencies_are_plans_of_their_own()
    {
        var packages = (await ApiClient.ReadAsync(await factory.CreateClient().GetAsync("api/billing/packages"))).AsArray();

        var prices = packages.ToDictionary(p => p!["id"]!.GetValue<string>(), p => p!["prices"]!.Deserialize<Dictionary<string, decimal>>());
        Assert.Equal(new Dictionary<string, decimal> { ["EUR"] = 6.50m, ["RUB"] = 600m }, prices["payg"]);
        Assert.Equal(new Dictionary<string, decimal> { ["EUR"] = 336m }, prices["studio-year"]);
    }

    [Fact]
    public async Task The_chosen_currency_is_charged()
    {
        var (client, user) = await SignInAsync();
        var order = (await ApiClient.ReadAsync(await OrderAsync(client, currency: "RUB")))["orderId"]!.GetValue<string>();
        Assert.Equal("payg-rub", factory.Payments.Requests[order]["planCode"]!.GetValue<string>());

        Assert.Equal(HttpStatusCode.NoContent, await NotifyAsync("payment.succeeded", order, user, package: "payg-rub"));
        Assert.Equal(SignUpBonus + StartTokens, await client.GetBalanceAsync());

        // Half of the money in the same currency is half of the tokens.
        await NotifyAsync("payment.refunded", order, user, package: "payg-rub", totalRefunded: 300m);
        Assert.Equal(SignUpBonus + (StartTokens / 2), await client.GetBalanceAsync());
    }

    [Fact]
    public async Task A_currency_without_a_price_is_refused()
    {
        var (client, _) = await SignInAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await OrderAsync(client, currency: "USD")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await OrderAsync(client, package: "studio-year", currency: "RUB")).StatusCode);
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
        var body = new { packageId = "payg", returnPath = "/app", email = "forger@example.com" };
        await ApiClient.AssertErrorAsync(await forger.PostAsJsonAsync("api/billing/orders", body), 401, "sign_in_required");
    }

    [Fact]
    public async Task Buyer_and_price_cannot_be_chosen_by_the_request()
    {
        var (client, _) = await SignInAsync();
        var body = new
        {
            packageId = "payg", returnPath = "/ru/app?project=1", locale = "ru", termsVersion = "2026-12-29",
            userId = Guid.NewGuid(), price = 0.01, tokens = 999_999_999,
        };
        var answer = await ApiClient.ReadAsync(await client.Http.PostAsJsonAsync("api/billing/orders", body));

        var order = answer["orderId"]!.GetValue<string>();
        Assert.Equal($"https://card.test/{order}", answer["url"]!.GetValue<string>());
        var request = factory.Payments.Requests[order];
        Assert.EndsWith("@example.com", request["email"]!.GetValue<string>());
        Assert.Equal(("payg", "ru", true), (request["planCode"]!.GetValue<string>(), request["locale"]!.GetValue<string>(), request["direct"]!.GetValue<bool>()));
        Assert.Equal($"http://localhost/ru/app?project=1&order={order}", request["returnUrl"]!.GetValue<string>());
        Assert.Null(request["price"]);
    }

    [Fact]
    public async Task The_order_remembers_which_terms_the_buyer_has_agreed_to()
    {
        var (client, _) = await SignInAsync();
        var body = new { packageId = "payg", returnPath = "/app", locale = "de", termsVersion = "2026-12-28", agreement = "I agree" };
        var answer = await ApiClient.ReadAsync(await client.Http.PostAsJsonAsync("api/billing/orders", body));

        var id = Guid.Parse(answer["orderId"]!.GetValue<string>());
        await using var scope = factory.Services.CreateAsyncScope();
        var order = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<PaymentOrder>().AsNoTracking().SingleAsync(o => o.Id == id);
        Assert.Equal(("2026-12-28", "I agree", "de"), (order.TermsVersion, order.Agreement, order.Locale));
        Assert.EndsWith("@example.com", order.Email);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Nothing_is_sold_without_the_agreement(string? termsVersion)
    {
        var (client, _) = await SignInAsync();
        var body = new { packageId = "payg", returnPath = "/app", termsVersion };
        await ApiClient.AssertErrorAsync(await client.Http.PostAsJsonAsync("api/billing/orders", body), 400, "terms_required");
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
        Assert.Equal(HttpStatusCode.NotFound, await NotifyAsync("payment.succeeded", order, user, package: "studio-month"));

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

    [Fact]
    public async Task Month_starts_with_all_tokens_and_the_rest_of_the_last_one_is_lost()
    {
        var (client, user) = await SignInAsync();
        var (order, subscription) = await SubscribeAsync(client, user, "studio-month", DateTimeOffset.UtcNow.AddDays(-20), 1);
        await SpeakAsync(client, 1000);
        // Tokens of the subscription go first, those that do not expire stay.
        Assert.Equal(SignUpBonus + MonthlyTokens - 1000, await client.GetBalanceAsync());

        var renewal = Guid.NewGuid();
        await PaySubscriptionAsync(order, user, "studio-month", subscription, renewal, DateTimeOffset.UtcNow, 1);
        Assert.Equal(SignUpBonus + MonthlyTokens, await client.GetBalanceAsync());

        await SpeakAsync(client, 10);
        await PaySubscriptionAsync(order, user, "studio-month", subscription, renewal, DateTimeOffset.UtcNow, 1);
        Assert.Equal(SignUpBonus + MonthlyTokens - 10, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Unpaid_month_gives_nothing()
    {
        var (client, user) = await SignInAsync();
        await SubscribeAsync(client, user, "studio-month", DateTimeOffset.UtcNow.AddDays(-40), 1);

        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());
        Assert.Null((await SessionAsync(client))["subscription"]);
    }

    [Fact]
    public async Task Paid_year_gives_tokens_month_by_month()
    {
        var (client, user) = await SignInAsync();
        await SubscribeAsync(client, user, "studio-year", DateTimeOffset.UtcNow.AddDays(-100), 12);

        Assert.Equal(SignUpBonus + MonthlyTokens, await client.GetBalanceAsync());
        var view = (await SessionAsync(client))["subscription"]!;
        Assert.Equal((MonthlyTokens, false), (view["tokensLeft"]!.GetValue<int>(), view["isCanceled"]!.GetValue<bool>()));
        Assert.InRange(view["refillsAt"]!.GetValue<DateTimeOffset>(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(31));
    }

    [Fact]
    public async Task Simultaneous_recordings_do_not_spend_the_same_tokens()
    {
        var (client, user) = await SignInAsync();
        await SubscribeAsync(client, user, "studio-month", DateTimeOffset.UtcNow, 1);
        using var scope = factory.Services.CreateScope();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            using var own = factory.Services.CreateScope();
            Assert.Equal(
                LedgerResult.Applied,
                await own.ServiceProvider.GetRequiredService<ISpeechBilling>().ChargeAsync(
                    Guid.Parse(user), Guid.NewGuid(), 80_000, null, default));
        }));

        Assert.Equal(SignUpBonus + MonthlyTokens - 640_000, await client.GetBalanceAsync());
        var wallet = scope.ServiceProvider.GetRequiredService<ISpeechBilling>();
        var job = Guid.NewGuid();
        // 60,000 of the subscription and 1,000 of the bonus, and back.
        Assert.Equal(LedgerResult.Applied, await wallet.ChargeAsync(Guid.Parse(user), job, 61_000, null, default));
        Assert.Equal(SignUpBonus - 1000, await client.GetBalanceAsync());
        Assert.Equal(LedgerResult.InsufficientFunds, await wallet.ChargeAsync(Guid.Parse(user), Guid.NewGuid(), SignUpBonus, null, default));
        await wallet.RefundAsync(Guid.Parse(user), job, null, default);
        await wallet.RefundAsync(Guid.Parse(user), job, null, default);
        Assert.Equal(SignUpBonus + 60_000, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Canceled_subscription_works_until_the_end_and_another_one_can_be_bought()
    {
        var (client, user) = await SignInAsync();
        var (_, subscription) = await SubscribeAsync(client, user, "studio-month", DateTimeOffset.UtcNow, 1);
        await ApiClient.AssertErrorAsync(await OrderAsync(client, package: "studio-year"), 409, "already_subscribed");
        Assert.Equal(HttpStatusCode.OK, (await OrderAsync(client)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.Http.DeleteAsync("api/billing/subscription")).StatusCode);

        Assert.Contains(subscription.ToString(), factory.Payments.Canceled);
        Assert.True((await SessionAsync(client))["subscription"]!["isCanceled"]!.GetValue<bool>());
        Assert.Equal(SignUpBonus + MonthlyTokens, await client.GetBalanceAsync());
        Assert.Equal(HttpStatusCode.OK, (await OrderAsync(client, package: "studio-year")).StatusCode);
    }

    [Fact]
    public async Task Account_is_not_deleted_while_its_payments_cannot_be_stopped()
    {
        // Its own API: the gateway is switched off here.
        await using var own = new PaidApiFactory();
        await ((IAsyncLifetime)own).InitializeAsync();
        var tests = new PaymentTests(own);
        var (client, user) = await tests.SignInAsync();
        var (_, subscription) = await tests.SubscribeAsync(client, user, "studio-month", DateTimeOffset.UtcNow, 1);

        own.Payments.IsDown = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.Http.DeleteAsync("api/session/account")).StatusCode);
        Assert.Equal(SignUpBonus + MonthlyTokens, await client.GetBalanceAsync());

        own.Payments.IsDown = false;
        Assert.Equal(HttpStatusCode.NoContent, (await client.Http.DeleteAsync("api/session/account")).StatusCode);
        Assert.Contains(subscription.ToString(), own.Payments.Canceled);
    }

    [Fact]
    public async Task Refund_of_the_current_payment_ends_the_subscription()
    {
        var (client, user) = await SignInAsync();
        var first = Guid.NewGuid();
        var (order, subscription) = await SubscribeAsync(client, user, "studio-month", DateTimeOffset.UtcNow.AddDays(-30), 1, first);
        var second = Guid.NewGuid();
        await PaySubscriptionAsync(order, user, "studio-month", subscription, second, DateTimeOffset.UtcNow, 1);

        await SendAsync("payment.refunded", new { externalUserId = user, reference = order, planCode = "studio-month", isFull = true, subscriptionId = subscription, paymentId = first });
        Assert.Equal(SignUpBonus + MonthlyTokens, await client.GetBalanceAsync());

        await SendAsync("payment.refunded", new { externalUserId = user, reference = order, planCode = "studio-month", isFull = true, subscriptionId = subscription, paymentId = second });
        Assert.Equal(SignUpBonus, await client.GetBalanceAsync());
    }

    [Fact]
    public async Task Promo_code_reaches_the_gateway_only_for_packages_that_accept_it()
    {
        var (client, _) = await SignInAsync();

        await ApiClient.AssertErrorAsync(await OrderAsync(client, promoCode: "MINUS20"), 400, "promo_not_allowed");
        await ApiClient.AssertErrorAsync(await OrderAsync(client, package: "studio-year", promoCode: FakePaymentGateway.RefusedPromo), 400, "promo_refused");
        var order = (await ApiClient.ReadAsync(await OrderAsync(client, package: "studio-year", promoCode: " MINUS20 ")))["orderId"]!.GetValue<string>();

        Assert.Equal("MINUS20", factory.Payments.Requests[order]["promoCode"]!.GetValue<string>());
    }

    private async Task<(string Order, Guid Subscription)> SubscribeAsync(
        ApiClient client, string user, string package, DateTimeOffset paidAt, int months, Guid? payment = null)
    {
        var order = (await ApiClient.ReadAsync(await OrderAsync(client, package: package)))["orderId"]!.GetValue<string>();
        var subscription = Guid.NewGuid();
        factory.Payments.SetState(order, "paid", "succeeded");
        // Paid, but until when is not known yet.
        Assert.Equal("pending", await StateAsync(client, order));
        await PaySubscriptionAsync(order, user, package, subscription, payment ?? Guid.NewGuid(), paidAt, months);
        Assert.Equal("paid", await StateAsync(client, order));
        return (order, subscription);
    }

    private async Task PaySubscriptionAsync(
        string order, string user, string package, Guid subscription, Guid payment, DateTimeOffset paidAt, int months) =>
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync("payment.succeeded", new
        {
            externalUserId = user, reference = order, planCode = package, subscriptionId = subscription, paymentId = payment,
            paidAt, periodEnd = paidAt.AddMonths(months),
        }));

    private static async Task SpeakAsync(ApiClient client, int characters) =>
        await ApiClient.ReadAsync(await client.CreateSpeechAsync(await client.CreateVoiceAsync(), new string('a', characters)));

    private static async Task<JsonNode> SessionAsync(ApiClient client) =>
        await ApiClient.ReadAsync(await client.Http.GetAsync("api/session"));

    private async Task<(ApiClient Client, string UserId)> SignInAsync()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync();
        // The identifier is not shown to people, so it is read from a request to pay.
        var order = await CreateOrderAsync(client);
        return (client, factory.Payments.Requests[order]["externalUserId"]!.GetValue<string>());
    }

    private static Task<HttpResponseMessage> OrderAsync(ApiClient client, string returnPath = "/app", string? email = null, string package = "payg", string? promoCode = null, string? currency = null) =>
        client.Http.PostAsJsonAsync("api/billing/orders", new { packageId = package, returnPath, email, promoCode, currency, termsVersion = "2026-12-29" });

    private static async Task<string> CreateOrderAsync(ApiClient client) =>
        (await ApiClient.ReadAsync(await OrderAsync(client)))["orderId"]!.GetValue<string>();

    private static async Task<string> StateAsync(ApiClient client, string order) =>
        (await ApiClient.ReadAsync(await client.Http.GetAsync($"api/billing/orders/{order}")))["state"]!.GetValue<string>();

    [Fact]
    public async Task Authenticated_but_invalid_notifications_are_distinct_from_ignored_events()
    {
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync("subscription.canceled", new { }));
        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync("payment.succeeded", null));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync("unknown", new { }));
    }

    private async Task<HttpStatusCode> NotifyAsync(
        string type, string order, string user, string package = "payg", bool isFull = false, decimal? totalRefunded = null,
        string secret = PaidApiFactory.SigningSecret, DateTimeOffset? at = null) =>
        await SendAsync(type, new { externalUserId = user, reference = order, planCode = package, isFull, totalRefunded }, secret, at);

    private async Task<HttpStatusCode> SendAsync(
        string type, object? data, string secret = PaidApiFactory.SigningSecret, DateTimeOffset? at = null)
    {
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
