using System.Net;
using System.Net.Sockets;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Infrastructure.Identity;

/// <summary>
/// Sends one webhook without redirects. DNS is resolved inside the connect callback and private addresses are refused,
/// so a receiver host cannot turn the worker into a client of the internal network.
/// </summary>
internal sealed class WebhookSender(IHttpClientFactory clients, TimeProvider clock) : IWebhookSender
{
    public const string ClientName = "api-webhooks";

    public async Task SendAsync(WebhookDelivery delivery, ApiKey key, CancellationToken ct)
    {
        if (key.WebhookUrl is not { } url || !WebhookPolicy.IsWebhookAddress(url))
        {
            throw new HttpRequestException("The webhook address is not acceptable.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(delivery.Payload, Encoding.UTF8, "application/json"),
        };
        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        request.Headers.Add("X-VoiceCloning-Delivery", delivery.Id.ToString());
        request.Headers.Add("X-VoiceCloning-Event", delivery.EventType);
        request.Headers.Add("X-VoiceCloning-Timestamp", timestamp);
        request.Headers.Add("X-VoiceCloning-Signature-256", $"sha256={Signature(delivery, timestamp, key)}");

        using var response = await clients.CreateClient(ClientName).SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"The webhook receiver answered {(int)response.StatusCode}.");
        }
    }

    private static string Signature(WebhookDelivery delivery, string timestamp, ApiKey key) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(
            Convert.FromHexString(WebhookPolicy.SigningSecret(key)),
            Encoding.UTF8.GetBytes($"{delivery.Id}.{timestamp}.{delivery.Payload}")));

    public static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.None,
        EnableMultipleHttp2Connections = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        ConnectCallback = ConnectAsync,
    };

    private static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);
        var publicAddresses = addresses.Where(IsPublicAddress).ToArray();
        if (publicAddresses.Length == 0)
        {
            throw new HttpRequestException("The webhook host does not resolve to a public address.");
        }

        Exception? failure = null;
        foreach (var address in publicAddresses)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failure = exception;
                socket.Dispose();
            }
        }

        throw new HttpRequestException("The webhook host could not be reached.", failure);
    }

    private static bool IsPublicAddress(IPAddress original)
    {
        var address = original.IsIPv4MappedToIPv6 ? original.MapToIPv4() : original;
        if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6Multicast || address.IsIPv6SiteLocal)
        {
            return false;
        }

        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return bytes[0] switch
            {
                0 or 10 or 127 or >= 224 => false,
                100 when bytes[1] is >= 64 and <= 127 => false,
                169 when bytes[1] == 254 => false,
                172 when bytes[1] is >= 16 and <= 31 => false,
                192 when bytes[1] is 0 or 168 => false,
                198 when bytes[1] is 18 or 19 or 51 => false,
                203 when bytes[1] is 0 => false,
                _ => true,
            };
        }

        // Public IPv6 unicast is currently assigned from 2000::/3. Everything else, including unique-local,
        // link-local, multicast, NAT64 and unspecified addresses, is refused. Documentation ranges are refused too.
        return (bytes[0] & 0xe0) == 0x20
            && !(bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0d && bytes[3] == 0xb8)
            && !(bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x00 && bytes[3] == 0x00)
            && !(bytes[0] == 0x20 && bytes[1] == 0x02);
    }
}
