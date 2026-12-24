using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Infrastructure;

namespace VoiceCloning.Tests;

public sealed class GoogleTokenVerifierTests
{
    private const string ClientId = "site.apps.googleusercontent.com";
    private const string TokenUrl = "https://oauth2.googleapis.com/tokeninfo";
    private const string UserUrl = "https://openidconnect.googleapis.com/v1/userinfo";

    private readonly FakeGoogle _google = new();

    [Theory]
    [InlineData("true")]
    [InlineData("\"true\"")]
    public async Task Access_token_gives_the_account(string isVerified)
    {
        _google.Answers[UserUrl] = (HttpStatusCode.OK, CreateUser(isVerified));

        Assert.Equal(new GoogleIdentity("1001", "maria@example.com", "Maria"), await VerifyAsync());
        Assert.Equal([$"{TokenUrl} access_token=a%2Fb", $"{UserUrl} Bearer a/b"], _google.Requests);
    }

    [Fact]
    public async Task Access_token_given_to_another_application_is_rejected()
    {
        _google.Answers[TokenUrl] = (HttpStatusCode.OK, """{"aud":"other.apps.googleusercontent.com","sub":"1001"}""");

        Assert.Null(await VerifyAsync());
        Assert.Single(_google.Requests);
    }

    [Theory]
    [InlineData(TokenUrl, HttpStatusCode.BadRequest, """{"error":"invalid_token"}""")]
    [InlineData(TokenUrl, HttpStatusCode.OK, "{}")]
    [InlineData(UserUrl, HttpStatusCode.Unauthorized, """{"error":"invalid_request"}""")]
    public async Task Unknown_access_token_is_rejected(string url, HttpStatusCode status, string answer)
    {
        _google.Answers[url] = (status, answer);

        Assert.Null(await VerifyAsync());
    }

    [Theory]
    [InlineData("false")]
    [InlineData("\"false\"")]
    [InlineData("null")]
    public async Task Account_with_an_unconfirmed_email_is_rejected(string isVerified)
    {
        _google.Answers[UserUrl] = (HttpStatusCode.OK, CreateUser(isVerified));

        Assert.Null(await VerifyAsync());
    }

    [Fact]
    public async Task Account_without_an_email_is_rejected()
    {
        _google.Answers[UserUrl] = (HttpStatusCode.OK, """{"sub":"1001","name":"Maria"}""");

        Assert.Null(await VerifyAsync());
    }

    [Theory]
    [InlineData(TokenUrl, HttpStatusCode.ServiceUnavailable, "")]
    [InlineData(TokenUrl, HttpStatusCode.OK, "<html>Maintenance</html>")]
    [InlineData(UserUrl, HttpStatusCode.TooManyRequests, "")]
    public async Task Failure_of_google_is_not_an_invalid_token(string url, HttpStatusCode status, string answer)
    {
        _google.Answers[url] = (status, answer);

        var exception = await Assert.ThrowsAsync<AppException>(() => VerifyAsync());

        Assert.Equal((ErrorKind.Unavailable, "service_unavailable"), (exception.Kind, exception.Code));
    }

    [Fact]
    public async Task Sign_in_is_off_without_a_client_id()
    {
        _google.Answers[TokenUrl] = (HttpStatusCode.OK, """{"aud":""}""");

        Assert.Null(await VerifyAsync(clientId: ""));
        Assert.Empty(_google.Requests);
    }

    private static string CreateUser(string isVerified) =>
        $$"""{"sub":"1001","name":"Maria","email":"maria@example.com","email_verified":{{isVerified}}}""";

    private Task<GoogleIdentity?> VerifyAsync(string clientId = ClientId)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new("Google:ClientId", clientId)]).Build();
        return new ServiceCollection()
            .AddInfrastructure(configuration)
            .ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => _google))
            .BuildServiceProvider()
            .GetRequiredService<IGoogleTokenVerifier>()
            .VerifyAccessTokenAsync("a/b", default);
    }

    private sealed class FakeGoogle : HttpMessageHandler
    {
        public Dictionary<string, (HttpStatusCode Status, string Body)> Answers { get; } = new()
        {
            [TokenUrl] = (HttpStatusCode.OK, $$"""{"aud":"{{ClientId}}","sub":"1001","email_verified":"true"}"""),
            [UserUrl] = (HttpStatusCode.OK, CreateUser("true")),
        };

        public List<string> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.ToString();
            var token = request.Content is null
                ? request.Headers.Authorization!.ToString()
                : await request.Content.ReadAsStringAsync(ct);
            Requests.Add($"{url} {token}");
            var (status, body) = Answers[url];
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }
}
