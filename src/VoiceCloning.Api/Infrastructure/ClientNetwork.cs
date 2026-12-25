namespace VoiceCloning.Api.Infrastructure;

internal static class ClientNetwork
{
    /// <summary>Set by the network in front of the site: Cloudflare, or a reverse proxy that knows countries.</summary>
    private static readonly string[] CountryHeaders = ["CF-IPCountry", "X-Country-Code"];

    /// <summary>What Cloudflare says when it does not know the country, and for visitors who come through Tor.</summary>
    private static readonly string[] UnknownCountries = ["XX", "T1"];

    public static string? IpAddress(HttpContext context) => context.Connection.RemoteIpAddress switch
    {
        null => null,
        { IsIPv4MappedToIPv6: true } address => address.MapToIPv4().ToString(),
        { } address => address.ToString(),
    };

    public static string? Country(HttpRequest request) => CountryHeaders
        .Select(name => request.Headers[name].ToString().ToUpperInvariant())
        .FirstOrDefault(country => country.Length == 2 && country.All(char.IsAsciiLetter) && !UnknownCountries.Contains(country));
}
