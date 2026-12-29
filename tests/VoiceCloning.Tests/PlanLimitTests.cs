using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Billing;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests;

/// <summary>Has the limits of the real service.</summary>
public sealed class LimitedApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Billing:FreeLimits:Voices", "2");
        builder.UseSetting("Billing:FreeLimits:Projects", "3");
        builder.UseSetting("Billing:FreeLimits:ActiveJobs", "1");
        builder.UseSetting("Billing:FreeLimits:SeveralTexts", "false");
        builder.UseSetting("Billing:FreeLimits:Api", "false");
    }
}

public sealed class PlanLimitTests(LimitedApiFactory factory) : IClassFixture<LimitedApiFactory>
{
    private readonly ApiClient _client = new(factory);

    [Theory]
    [InlineData(null, 2, 3)]
    [InlineData("start-month", 10, 20)]
    [InlineData("studio-year", 20, 100)]
    [InlineData("payg", 20, 100)]
    public async Task Plan_decides_how_many_voices_and_projects_there_can_be(string? package, int voices, int projects)
    {
        await _client.SignInAsync();
        if (package is not null)
        {
            await BuyAsync(package);
        }

        var session = await ApiClient.ReadAsync(await _client.Http.GetAsync("api/session"));
        Assert.Equal(package is not null, session["trainingIncluded"]!.GetValue<bool>());
        Assert.Empty(session["activeTrainingVoiceIds"]!.AsArray());

        for (var number = 0; number < voices; number++)
        {
            await _client.CreateVoiceAsync();
        }

        await ApiClient.AssertErrorAsync(
            await _client.UploadVoiceAsync(TestAudio.CreateWav(seconds: 6)), 409, "voice_limit_reached");

        await _client.Http.GetAsync("api/projects");
        for (var number = 1; number < projects; number++)
        {
            await CreateProjectAsync();
        }

        await ApiClient.AssertErrorAsync(
            await _client.Http.PostAsJsonAsync("api/projects", new { name = "One more" }), 409, "project_limit_reached");
    }

    [Fact]
    public async Task Several_texts_at_once_need_a_paid_plan()
    {
        await _client.SignInAsync();
        var projectId = await CreateProjectAsync();
        var voiceId = await _client.CreateVoiceAsync();
        var path = $"api/projects/{projectId}/texts";
        List<string> textIds = [];
        foreach (var text in (string[])["First", "Second", "Third"])
        {
            textIds.Add((await ApiClient.ReadAsync(await _client.Http.PostAsJsonAsync(path, new { text })))["id"]!.GetValue<string>());
        }

        Task<HttpResponseMessage> VoiceAsync(IEnumerable<string> ids) =>
            _client.Http.PostAsJsonAsync($"{path}/voice", new { textIds = ids, voiceId, allowExternal = false });

        await ApiClient.AssertErrorAsync(await VoiceAsync(textIds), 402, "paid_plan_required");
        Assert.Single((await ApiClient.ReadAsync(await VoiceAsync(textIds.Take(1)))).AsArray());

        await BuyAsync("start-month");
        Assert.Equal(2, (await ApiClient.ReadAsync(await VoiceAsync(textIds.Skip(1)))).AsArray().Count);
    }

    [Fact]
    public async Task Api_and_its_keys_need_a_paid_plan()
    {
        await _client.SignInAsync();
        Task<HttpResponseMessage> IssueAsync() => _client.Http.PostAsJsonAsync("api/keys", new { name = "Script", canCreate = true });
        async Task<bool> IsIncludedAsync() =>
            (await ApiClient.ReadAsync(await _client.Http.GetAsync("api/session")))["apiIncluded"]!.GetValue<bool>();

        await ApiClient.AssertErrorAsync(await IssueAsync(), 402, "api_plan_required");
        Assert.False(await IsIncludedAsync());

        var order = await BuyAsync("start-month");
        Assert.True(await IsIncludedAsync());
        using var script = factory.CreateClient();
        script.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await ApiClient.ReadAsync(await IssueAsync()))["secret"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, (await script.GetAsync("api/v1/access")).StatusCode);

        await ChangeAsync(db => db.Subscriptions.Single(s => s.Id == order).EndNow(DateTimeOffset.UtcNow));
        // The first is what the MCP server asks before anything else.
        await ApiClient.AssertErrorAsync(await script.GetAsync("api/v1/access"), 402, "api_plan_required");
        await ApiClient.AssertErrorAsync(await script.GetAsync("api/v1/voices"), 402, "api_plan_required");
        await ApiClient.AssertErrorAsync(
            await script.PostAsJsonAsync("api/v1/speech", new { voiceId = Guid.NewGuid(), text = "Hello" }), 402, "api_plan_required");
        Assert.Single((await ApiClient.ReadAsync(await _client.Http.GetAsync("api/keys"))).AsArray());

        await BuyAsync("payg");
        Assert.Equal(HttpStatusCode.OK, (await script.GetAsync("api/v1/access")).StatusCode);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData("start-year", 2)]
    [InlineData("payg", 3)]
    public async Task Plan_decides_how_many_recordings_are_made_at_the_same_time(string? package, int count)
    {
        await _client.SignInAsync();
        if (package is not null)
        {
            await BuyAsync(package);
        }

        var voiceId = await _client.CreateVoiceAsync();
        for (var number = 0; number < count; number++)
        {
            // Never finishes in this test.
            await ApiClient.ReadAsync(await _client.CreateSpeechAsync(voiceId, $"{number} {FakeVoiceGateway.SlowText}"));
        }

        await ApiClient.AssertErrorAsync(await _client.CreateSpeechAsync(voiceId, "One more"), 409, "too_many_active_jobs");
    }

    [Fact]
    public async Task After_a_plan_everything_stays_but_nothing_can_be_added()
    {
        await _client.SignInAsync();
        var order = await BuyAsync("studio-month");
        for (var number = 0; number < 3; number++)
        {
            await _client.CreateVoiceAsync();
        }

        await ChangeAsync(db => db.Subscriptions.Single(s => s.Id == order).EndNow(DateTimeOffset.UtcNow));

        await ApiClient.AssertErrorAsync(
            await _client.UploadVoiceAsync(TestAudio.CreateWav(seconds: 6)), 409, "voice_limit_reached");
        var voices = await ApiClient.ReadAsync(await _client.Http.GetAsync("api/voices"));
        Assert.Equal(3, voices.AsArray().Count(voice => !voice!["isPreset"]!.GetValue<bool>()));
    }

    [Fact]
    public async Task Refunded_purchase_does_not_count()
    {
        await _client.SignInAsync();
        var id = await BuyAsync("payg");
        using var scope = factory.Services.CreateScope();
        var orders = scope.ServiceProvider.GetRequiredService<IPaymentOrderRepository>();
        var plans = scope.ServiceProvider.GetRequiredService<IPlanService>();
        var order = (await orders.FindAsync(id, default))!;
        Assert.Equal(20, (await plans.GetLimitsAsync(order.UserId, default)).Voices);

        var wallet = scope.ServiceProvider.GetRequiredService<IWalletRepository>();
        await wallet.TakeBackAsync(order, Guid.NewGuid(), order.Tokens / 2, DateTimeOffset.UtcNow, default);
        Assert.Equal(20, (await plans.GetLimitsAsync(order.UserId, default)).Voices);
        await wallet.TakeBackAsync(order, Guid.NewGuid(), order.Tokens, DateTimeOffset.UtcNow, default);
        Assert.Equal(2, (await plans.GetLimitsAsync(order.UserId, default)).Voices);
    }

    [Fact]
    public async Task Price_list_says_what_comes_with_a_plan()
    {
        var packages = (await ApiClient.ReadAsync(await _client.Http.GetAsync("api/billing/packages"))).AsArray();

        var limits = packages.Single(package => package!["id"]!.GetValue<string>() == "start-month")!["limits"]!;
        Assert.Equal(
            (10, 20, 2, true),
            (limits["voices"]!.GetValue<int>(), limits["projects"]!.GetValue<int>(), limits["activeJobs"]!.GetValue<int>(),
                limits["severalTexts"]!.GetValue<bool>()));
    }

    /// <summary>Returns the order, which is also the name of the subscription in the test mode.</summary>
    private async Task<Guid> BuyAsync(string packageId)
    {
        var order = (await ApiClient.ReadAsync(await _client.Http.PostAsJsonAsync(
            "api/billing/orders", new { packageId, returnPath = "/app", termsVersion = "2026-12-29" })))["orderId"]!.GetValue<Guid>();
        Assert.Equal(
            HttpStatusCode.NoContent, (await _client.Http.PostAsync($"api/billing/orders/{order}/test-payment", null)).StatusCode);
        return order;
    }

    private async Task<string> CreateProjectAsync() => (await ApiClient.ReadAsync(
        await _client.Http.PostAsJsonAsync("api/projects", new { name = "Podcast" })))["id"]!.GetValue<string>();

    private async Task ChangeAsync(Action<AppDbContext> change)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        change(db);
        await db.SaveChangesAsync();
    }
}
