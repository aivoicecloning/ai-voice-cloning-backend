using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace VoiceCloning.Tests;

public sealed class AnalyticsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Signed_in_users_are_connected_to_their_events_and_can_be_filtered()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync("admin");
        var visitor = Guid.NewGuid();
        await TrackAsync(client, "page_view", visitor, "198.51.100.8", "nl");
        await TrackAsync(client, "signed_in", visitor, "198.51.100.8", "nl");
        await TrackAsync(client, "signed_in", visitor, "198.51.100.8", "nl");

        var data = await ReadAnalyticsAsync(client, "api/analytics/users?days=30&ip=198.51.100.8");

        var row = Assert.Single(data["rows"]!.AsArray())!;
        Assert.Equal("admin@example.com", row["email"]!.GetValue<string>());
        Assert.Equal("198.51.100.8", row["ipAddress"]!.GetValue<string>());
        Assert.Equal("NL", row["country"]!.GetValue<string>());
        Assert.Equal(1, row["pageViews"]!.GetValue<int>());
        Assert.Equal(2, row["events"]!.GetValue<int>());
        Assert.Empty(row["tools"]!.AsArray());

        foreach (var query in (string[])[
                     "user=admin@example.com&ip=198.51.100.8", "user=admin&ip=198.51.100.8",
                     $"user={row["actorId"]}&ip=198.51.100.8", "ip=198.51", "country=nl&ip=198.51.100.8"])
        {
            Assert.Equal(1, (await ReadAnalyticsAsync(client, $"api/analytics/users?{query}"))["total"]!.GetValue<int>());
        }

        foreach (var query in (string[])[
                     "user=other@example.com&ip=198.51.100.8", "ip=192.0.2.200&user=admin",
                     "country=US&ip=198.51.100.8", "tool=speech_created&ip=198.51.100.8"])
        {
            var total = (await ReadAnalyticsAsync(client, $"api/analytics/users?{query}"))["total"]!.GetValue<int>();
            Assert.True(total == 0, $"{query}: expected no rows, got {total}");
        }
    }

    [Fact]
    public async Task Visitor_rows_inherit_the_email_of_the_account_the_browser_signed_into()
    {
        var client = new ApiClient(factory);
        var visitor = Guid.NewGuid();
        await TrackAsync(client, "page_view", visitor, "198.18.0.42", "nl");
        await TrackAsync(client, "package_ordered", visitor, "198.18.0.42", "nl");

        await client.SignInAsync("admin");
        await TrackAsync(client, "page_view", visitor, "198.18.0.42", "nl");

        var data = await ReadAnalyticsAsync(client, "api/analytics/users?days=30&ip=198.18.0.42");

        var rows = data["rows"]!.AsArray();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.Equal("admin@example.com", row!["email"]!.GetValue<string>()));
        Assert.Single(rows, row => row!["events"]!.GetValue<int>() == 1);
    }

    [Fact]
    public async Task Custom_period_decides_which_events_are_counted()
    {
        var client = new ApiClient(factory);
        await client.SignInAsync("admin");
        await TrackAsync(client, "page_view", Guid.NewGuid(), "203.0.113.8", "US");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var before = today.AddDays(-10);
        var yesterday = today.AddDays(-1);
        string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var past = await ReadAnalyticsAsync(
            client, $"api/analytics/users?from={Date(before)}&to={Date(yesterday)}&ip=203.0.113.8");
        var current = await ReadAnalyticsAsync(
            client, $"api/analytics/users?from={Date(today)}&to={Date(today)}&ip=203.0.113.8");

        Assert.Equal(0, past["total"]!.GetValue<int>());
        Assert.Equal(1, current["total"]!.GetValue<int>());
    }

    [Fact]
    public async Task Voices_and_recordings_are_counted_by_the_server_with_the_program_they_came_from()
    {
        var person = new ApiClient(factory);
        await person.SignInAsync("counted-person");
        var voiceId = await person.CreateVoiceAsync();
        await ApiClient.ReadAsync(await person.CreateSpeechAsync(voiceId, "From the site"));
        person.Http.DefaultRequestHeaders.Add("Origin", "chrome-extension://abcdefghijklmnopabcdefghijklmnop");
        await ApiClient.ReadAsync(await person.CreateSpeechAsync(voiceId, "From the extension"));
        // A page opened before the update still reports what the server has already counted.
        await TrackAsync(person, "speech_created", Guid.NewGuid(), "192.0.2.77", "DE");
        // Nothing was made, so nothing is counted.
        Assert.False((await person.CreateSpeechAsync(voiceId, "")).IsSuccessStatusCode);

        var admin = new ApiClient(factory);
        await admin.SignInAsync("admin");
        var data = await ReadAnalyticsAsync(admin, "api/analytics/users?user=counted-person@example.com");
        var row = Assert.Single(data["rows"]!.AsArray())!;
        Assert.Equal("counted-person@example.com", row["email"]!.GetValue<string>());
        Assert.Null(row["ipAddress"]);
        Assert.Null(row["country"]);
        Assert.Equal(
            [("speech_created", 2), ("voice_created", 1)],
            row["tools"]!.AsArray().Select(tool => (tool!["name"]!.GetValue<string>(), tool["count"]!.GetValue<int>())));
        var byTool = await ReadAnalyticsAsync(
            admin, "api/analytics/users?tool=voice_created&user=counted-person@example.com");
        Assert.Equal(1, byTool["total"]!.GetValue<int>());

        var events = (await ReadAnalyticsAsync(admin, "api/analytics/summary"))["events"]!.AsArray()
            .Select(item => item!["name"]!.GetValue<string>()).ToArray();
        Assert.Contains("speech_created · site", events);
        Assert.Contains("speech_created · extension", events);
        Assert.DoesNotContain("speech_created", events);
    }

    [Fact]
    public async Task Deleting_the_account_removes_its_analytics()
    {
        var person = new ApiClient(factory);
        await person.SignInAsync("person-to-delete");
        await TrackAsync(person, "page_view", Guid.NewGuid(), "192.0.2.8", "DE");
        var admin = new ApiClient(factory);
        await admin.SignInAsync("admin");
        var before = await ReadAnalyticsAsync(admin, "api/analytics/users?user=person-to-delete@example.com");
        Assert.Equal(1, before["total"]!.GetValue<int>());

        Assert.Equal(HttpStatusCode.NoContent, (await person.Http.DeleteAsync("api/session/account")).StatusCode);

        var after = await ReadAnalyticsAsync(admin, "api/analytics/users?user=person-to-delete@example.com");
        Assert.Equal(0, after["total"]!.GetValue<int>());
    }

    private static async Task TrackAsync(
        ApiClient client, string name, Guid visitorId, string? ip = null, string? country = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/analytics/events")
        {
            Content = JsonContent.Create(new { name, path = "/app", locale = "en", referrer = (string?)null, visitorId }),
        };
        if (ip is not null) request.Headers.Add("X-Forwarded-For", ip);
        if (country is not null) request.Headers.Add("CF-IPCountry", country);
        var response = await client.Http.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<JsonNode> ReadAnalyticsAsync(ApiClient client, string path) =>
        await ApiClient.ReadAsync(await client.Http.GetAsync(path));
}
