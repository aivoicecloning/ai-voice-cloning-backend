using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Billing;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

/// <summary>The letters to buyers and the withdrawal from a contract. Payments are confirmed without money.</summary>
public sealed class WithdrawalTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private readonly FakeMailer _mailer = new();
    private WebApplicationFactory<Program> _host = null!;
    private ApiClient _client = null!;

    public async Task InitializeAsync()
    {
        _host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IPurchaseMailer>(_mailer)));
        _client = new ApiClient(_host);
        await _client.SignInAsync();
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task A_purchase_is_confirmed_once_and_only_when_it_is_paid()
    {
        var unpaid = await OrderAsync("payg");
        var paid = await BuyAsync("payg");

        await NotifyAsync();
        Assert.DoesNotContain(paid, _mailer.Purchases);

        _mailer.IsReady = true;
        _mailer.Broken = paid;
        await NotifyAsync();
        Assert.DoesNotContain(paid, _mailer.Purchases);

        _mailer.Broken = null;
        await NotifyAsync();
        await NotifyAsync();
        Assert.Single(_mailer.Purchases, paid);
        Assert.DoesNotContain(unpaid, _mailer.Purchases);
    }

    [Fact]
    public async Task A_letter_that_cannot_be_sent_does_not_hold_up_the_others()
    {
        var first = await BuyAsync("payg");
        var second = await BuyAsync("payg");
        (_mailer.IsReady, _mailer.Broken) = (true, second);

        await NotifyAsync();

        Assert.Contains(first, _mailer.Purchases);
        Assert.DoesNotContain(second, _mailer.Purchases);
    }

    [Fact]
    public async Task The_first_withdrawal_counts_and_is_confirmed_once()
    {
        var order = await BuyAsync("payg");
        _mailer.IsReady = true;

        Assert.Equal(HttpStatusCode.NoContent, (await WithdrawAsync(_client, order)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await WithdrawAsync(_client, order, "Somebody else")).StatusCode);
        await NotifyAsync();
        await NotifyAsync();

        Assert.Single(_mailer.Withdrawals, (order, "Maria Test", "maria@example.com"));
        var shown = Assert.Single((await ListAsync()));
        Assert.Equal(order, shown.Id);
        Assert.NotNull(shown.WithdrawnAt);
    }

    [Fact]
    public async Task A_withdrawn_subscription_is_not_paid_again()
    {
        var order = await BuyAsync("studio-month");
        (await WithdrawAsync(_client, order)).EnsureSuccessStatusCode();

        var session = await ApiClient.ReadAsync(await _client.Http.GetAsync("api/session"));
        Assert.True(session["subscription"]!["isCanceled"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Only_the_buyer_withdraws_and_only_from_what_is_paid()
    {
        var order = await BuyAsync("payg");
        var stranger = new ApiClient(_host);
        await stranger.StartSessionAsync();
        await ApiClient.AssertErrorAsync(await WithdrawAsync(stranger, order), 401, "sign_in_required");
        await stranger.SignInAsync();
        await ApiClient.AssertErrorAsync(await WithdrawAsync(stranger, order), 404, "not_found");
        await ApiClient.AssertErrorAsync(await WithdrawAsync(_client, order, email: "maria"), 400, "email_invalid");
        await ApiClient.AssertErrorAsync(await WithdrawAsync(_client, await OrderAsync("payg")), 409, "withdrawal_expired");
        Assert.Null(Assert.Single(await ListAsync()).WithdrawnAt);
    }

    [Fact]
    public async Task After_the_time_is_over_nothing_is_offered()
    {
        var order = await BuyAsync("payg");
        await using (var scope = _host.Services.CreateAsyncScope())
        {
            var paidAt = DateTimeOffset.UtcNow - PaymentOrder.WithdrawalPeriod;
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().PaymentOrders.Where(o => o.Id == order)
                .ExecuteUpdateAsync(set => set.SetProperty(o => o.PaidAt, paidAt));
        }

        Assert.Empty(await ListAsync());
        await ApiClient.AssertErrorAsync(await WithdrawAsync(_client, order), 409, "withdrawal_expired");
    }

    private async Task<Guid> OrderAsync(string packageId) =>
        (await ApiClient.ReadAsync(await _client.Http.PostAsJsonAsync(
            "api/billing/orders", new { packageId, returnPath = "/app", termsVersion = "2026-12-29" })))["orderId"]!.GetValue<Guid>();

    private async Task<Guid> BuyAsync(string packageId)
    {
        var order = await OrderAsync(packageId);
        (await _client.Http.PostAsync($"api/billing/orders/{order}/test-payment", null)).EnsureSuccessStatusCode();
        return order;
    }

    private async Task<PurchaseView[]> ListAsync() => (await _client.Http.GetFromJsonAsync<PurchaseView[]>("api/billing/orders"))!;

    private static Task<HttpResponseMessage> WithdrawAsync(
        ApiClient client, Guid order, string name = " Maria Test ", string email = "maria@example.com") =>
        client.Http.PostAsJsonAsync($"api/billing/orders/{order}/withdrawal", new { name, email });

    private async Task NotifyAsync()
    {
        await using var scope = _host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPurchaseNotifier>().RunAsync(default);
    }

    private sealed class FakeMailer : IPurchaseMailer
    {
        public List<Guid> Purchases { get; } = [];
        public List<(Guid, string?, string?)> Withdrawals { get; } = [];
        public bool IsReady { get; set; }
        public Guid? Broken { get; set; }

        public Task SendPurchaseAsync(PaymentOrder order, CancellationToken ct)
        {
            if (order.Id == Broken) throw new IOException("The mailbox does not answer");
            Purchases.Add(order.Id);
            return Task.CompletedTask;
        }

        public Task SendWithdrawalAsync(PaymentOrder order, CancellationToken ct)
        {
            Withdrawals.Add((order.Id, order.WithdrawalName, order.WithdrawalEmail));
            return Task.CompletedTask;
        }
    }
}
