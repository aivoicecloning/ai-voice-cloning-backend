using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace VoiceCloning.Tests;

public sealed class SupportTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly byte[] Png = [0x89, .. "PNG and the rest of it"u8];

    [Fact]
    public async Task A_message_with_an_image_reaches_the_administrator_and_nobody_else()
    {
        var person = new ApiClient(factory);
        await person.SignInAsync();
        var subject = $"Help {Guid.NewGuid()}";
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(person, subject, images: [Png])).StatusCode);

        await AssertForbiddenAsync(person, "api/support");
        var admin = new ApiClient(factory);
        await admin.SignInAsync("admin");
        var message = await FindAsync(admin, subject);
        Assert.Equal(("It does not work", 1), (message!["text"]!.GetValue<string>(), message["images"]!.GetValue<int>()));

        var image = $"api/support/{message["id"]}/images/0";
        await AssertForbiddenAsync(person, image);
        var answer = await admin.Http.GetAsync(image);
        Assert.Equal("image/png", answer.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await answer.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Http.GetAsync($"api/support/{message["id"]}/images/1")).StatusCode);

        // Nothing of the person stays when the account is deleted.
        await person.Http.DeleteAsync("api/session/account");
        Assert.Null(await FindAsync(admin, subject));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Http.GetAsync(image)).StatusCode);
    }

    [Fact]
    public async Task Wrong_messages_are_refused()
    {
        var stranger = new ApiClient(factory);
        await ApiClient.AssertErrorAsync(await SendAsync(stranger, "Hello"), 401, "sign_in_required");

        var person = new ApiClient(factory);
        await person.SignInAsync();
        await ApiClient.AssertErrorAsync(await SendAsync(person, new string('a', 151)), 400, "message_invalid");
        await ApiClient.AssertErrorAsync(await SendAsync(person, "Hello", images: ["<svg onload=alert(1)>"u8.ToArray()]), 400, "image_invalid");
        await ApiClient.AssertErrorAsync(await SendAsync(person, "Hello", images: [.. Enumerable.Repeat(Png, 6)]), 400, "image_invalid");
    }

    [Fact]
    public async Task An_account_without_an_email_has_to_give_one()
    {
        var person = new ApiClient(factory);
        await person.SignInWithTelegramAsync(Random.Shared.NextInt64(1, long.MaxValue));
        await ApiClient.AssertErrorAsync(await SendAsync(person, "Hello"), 400, "email_invalid");
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(person, "Hello", email: "maria@example.com")).StatusCode);
    }

    [Fact]
    public async Task Nobody_fills_the_disk()
    {
        var person = new ApiClient(factory);
        await person.SignInAsync();
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(person, "Hello")).StatusCode);
        }

        await ApiClient.AssertErrorAsync(await SendAsync(person, "Hello"), 409, "support_limit_reached");
    }

    [Theory]
    [InlineData("CF-IPCountry", "DE", "DE")]
    [InlineData("X-Country-Code", "ru", "RU")]
    [InlineData("CF-IPCountry", "XX", null)]
    [InlineData("CF-IPCountry", "T1", null)]
    [InlineData("CF-IPCountry", "<b>", null)]
    [InlineData("Other", "US", null)]
    public async Task The_country_comes_from_the_network(string header, string value, string? country)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "api/region");
        request.Headers.TryAddWithoutValidation(header, value);
        var response = await factory.CreateClient().SendAsync(request);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal(country, (await ApiClient.ReadAsync(response))["country"]?.GetValue<string>());
    }

    private static async Task AssertForbiddenAsync(ApiClient client, string path) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await client.Http.GetAsync(path)).StatusCode);

    private static async Task<JsonNode?> FindAsync(ApiClient admin, string subject) =>
        (await ApiClient.ReadAsync(await admin.Http.GetAsync("api/support"))).AsArray()
            .FirstOrDefault(m => m!["subject"]!.GetValue<string>() == subject);

    private static Task<HttpResponseMessage> SendAsync(ApiClient client, string subject, string? email = null, params byte[][] images)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(subject, Encoding.UTF8), "subject" }, { new StringContent("It does not work"), "message" },
        };
        if (email is not null)
        {
            form.Add(new StringContent(email), "email");
        }

        foreach (var image in images)
        {
            form.Add(new ByteArrayContent(image), "images", "picture.png");
        }

        return client.Http.PostAsync("api/support", form);
    }
}
