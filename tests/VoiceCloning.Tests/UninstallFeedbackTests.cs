using System.Net;
using System.Net.Http.Json;

namespace VoiceCloning.Tests;

public sealed class UninstallFeedbackTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Path = "api/uninstall-feedback";

    [Fact]
    public async Task A_reason_comes_without_a_session_and_only_the_administrator_reads_it()
    {
        var text = $"Too slow {Guid.NewGuid()}";
        var sent = await factory.CreateClient().PostAsJsonAsync(Path, new { text = $"  {text} ", locale = "de" });
        Assert.Equal(HttpStatusCode.NoContent, sent.StatusCode);

        var person = new ApiClient(factory);
        await person.SignInAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await person.Http.GetAsync(Path)).StatusCode);

        var admin = new ApiClient(factory);
        await admin.SignInAsync("admin");
        var shown = (await ApiClient.ReadAsync(await admin.Http.GetAsync(Path))).AsArray();
        Assert.Equal("de", shown.Single(f => f!["text"]!.GetValue<string>() == text)!["locale"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2001)]
    public async Task An_empty_or_endless_reason_is_refused(int length)
    {
        var text = new string(length == 1 ? ' ' : 'a', length);
        var answer = await factory.CreateClient().PostAsJsonAsync(Path, new { text });
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }
}
