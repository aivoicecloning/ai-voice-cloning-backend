using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Infrastructure;

namespace VoiceCloning.Tests;

public sealed class TelegramTokenVerifierTests
{
    private const string ClientId = "123456789";
    private const long UserId = 7_000_000_001;

    private readonly RsaSecurityKey _key = CreateKey("rsa");
    private readonly FakeKeyServer _server = new();
    private readonly ShiftedClock _clock = new();

    public TelegramTokenVerifierTests() => _server.Keys = [ToPublic(_key)];

    [Fact]
    public async Task Valid_token_gives_the_id_and_the_name()
    {
        var verifier = CreateVerifier();

        Assert.Equal(new TelegramIdentity(UserId, "Maria"), await VerifyAsync(verifier, CreateToken(_key)));
        Assert.Equal(new TelegramIdentity(UserId, "Maria"), await VerifyAsync(verifier, CreateToken(_key)));
        Assert.Equal(["https://oauth.telegram.org/.well-known/jwks.json"], _server.Requests);
    }

    [Fact]
    public async Task Es256_token_is_accepted_next_to_keys_of_unsupported_kinds()
    {
        var key = new ECDsaSecurityKey(ECDsa.Create(ECCurve.NamedCurves.nistP256)) { KeyId = "ec" };
        _server.Keys =
        [
            new { kty = "OKP", kid = "ed", crv = "Ed25519", alg = "EdDSA", x = "i6BEafXMEe4osXgUTffpKAm6Cn6F2bhqPZoclunTAV4" },
            ToPublic(key),
        ];

        Assert.NotNull(await VerifyAsync(CreateVerifier(), CreateToken(key, SecurityAlgorithms.EcdsaSha256)));
    }

    [Fact]
    public async Task Token_for_another_application_is_rejected() =>
        await AssertRejectedAsync(CreateToken(_key, audience: "987654321"));

    [Fact]
    public async Task Token_of_another_issuer_is_rejected() =>
        await AssertRejectedAsync(CreateToken(_key, issuer: "https://example.com"));

    [Fact]
    public async Task Expired_token_is_rejected() =>
        await AssertRejectedAsync(CreateToken(_key, issuedMinutesAgo: 5, lifetimeMinutes: 3));

    [Fact]
    public async Task Token_issued_long_ago_is_rejected() =>
        await AssertRejectedAsync(CreateToken(_key, issuedMinutesAgo: 11));

    [Fact]
    public async Task Token_signed_by_another_key_is_rejected()
    {
        await AssertRejectedAsync(CreateToken(CreateKey("rsa")));
        await AssertRejectedAsync(CreateToken(CreateKey("unknown")));
    }

    [Fact]
    public async Task Token_with_another_algorithm_is_rejected() =>
        await AssertRejectedAsync(CreateToken(_key, SecurityAlgorithms.RsaSha512));

    [Theory]
    [InlineData("not a token")]
    [InlineData("a.b.c")]
    public async Task Malformed_token_is_rejected(string token) => await AssertRejectedAsync(token);

    [Fact]
    public async Task Token_without_a_user_id_is_rejected() =>
        await AssertRejectedAsync(CreateToken(_key, withUserId: false));

    [Fact]
    public async Task Unknown_key_reloads_the_keys_at_most_once_a_minute()
    {
        var verifier = CreateVerifier();
        await VerifyAsync(verifier, CreateToken(_key));
        var newKey = CreateKey("new");
        _server.Keys = [ToPublic(newKey)];

        Assert.Null(await VerifyAsync(verifier, CreateToken(newKey)));
        Assert.Single(_server.Requests);

        _clock.Shift = TimeSpan.FromMinutes(2);
        Assert.NotNull(await VerifyAsync(verifier, CreateToken(newKey)));
        Assert.Equal(2, _server.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway, "")]
    [InlineData(HttpStatusCode.OK, "<html>Maintenance</html>")]
    public async Task Broken_key_server_is_not_an_invalid_token(HttpStatusCode status, string body)
    {
        _server.Failure = new HttpResponseMessage(status) { Content = new StringContent(body) };

        var exception = await Assert.ThrowsAsync<AppException>(() => VerifyAsync(CreateVerifier(), CreateToken(_key)));

        Assert.Equal((ErrorKind.Unavailable, "service_unavailable"), (exception.Kind, exception.Code));
    }

    [Fact]
    public async Task Sign_in_is_off_without_a_client_id()
    {
        Assert.Null(await VerifyAsync(CreateVerifier(clientId: ""), CreateToken(_key, audience: "")));
        Assert.Empty(_server.Requests);
    }

    private async Task AssertRejectedAsync(string token) => Assert.Null(await VerifyAsync(CreateVerifier(), token));

    private static Task<TelegramIdentity?> VerifyAsync(ITelegramTokenVerifier verifier, string token) =>
        verifier.VerifyAsync(token, default);

    private ITelegramTokenVerifier CreateVerifier(string clientId = ClientId)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("Telegram:ClientId", clientId)])
            .Build();
        return new ServiceCollection()
            .AddInfrastructure(configuration)
            .AddSingleton<TimeProvider>(_clock)
            .ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => _server))
            .BuildServiceProvider()
            .GetRequiredService<ITelegramTokenVerifier>();
    }

    private static string CreateToken(
        SecurityKey key, string algorithm = SecurityAlgorithms.RsaSha256, string audience = ClientId,
        string issuer = "https://oauth.telegram.org", int issuedMinutesAgo = 0, int lifetimeMinutes = 60,
        bool withUserId = true)
    {
        var issuedAt = DateTime.UtcNow.AddMinutes(-issuedMinutesAgo);
        var claims = new Dictionary<string, object> { ["sub"] = "1234123412341234123", ["name"] = "Maria" };
        if (withUserId)
        {
            claims["id"] = UserId;
        }

        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = issuedAt,
            Expires = issuedAt.AddMinutes(lifetimeMinutes),
            Claims = claims,
            SigningCredentials = new SigningCredentials(key, algorithm),
        });
    }

    private static RsaSecurityKey CreateKey(string id) => new(RSA.Create(2048)) { KeyId = id };

    private static object ToPublic(RsaSecurityKey key)
    {
        var parameters = key.Rsa.ExportParameters(includePrivateParameters: false);
        return new
        {
            kty = "RSA", kid = key.KeyId, alg = "RS256",
            n = Base64UrlEncoder.Encode(parameters.Modulus), e = Base64UrlEncoder.Encode(parameters.Exponent),
        };
    }

    private static object ToPublic(ECDsaSecurityKey key)
    {
        var point = key.ECDsa.ExportParameters(includePrivateParameters: false).Q;
        return new
        {
            kty = "EC", kid = key.KeyId, alg = "ES256", crv = "P-256",
            x = Base64UrlEncoder.Encode(point.X), y = Base64UrlEncoder.Encode(point.Y),
        };
    }

    private sealed class FakeKeyServer : HttpMessageHandler
    {
        public object[] Keys { get; set; } = [];
        public HttpResponseMessage? Failure { get; set; }
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request.RequestUri!.ToString());
            return Task.FromResult(Failure ?? new HttpResponseMessage
            {
                Content = new StringContent(JsonSerializer.Serialize(new { keys = Keys })),
            });
        }
    }

    private sealed class ShiftedClock : TimeProvider
    {
        public TimeSpan Shift { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Shift;
    }
}
