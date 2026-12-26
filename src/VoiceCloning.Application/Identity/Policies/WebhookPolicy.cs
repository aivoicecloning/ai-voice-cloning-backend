using System.Security.Cryptography;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public static class WebhookPolicy
{
    public static bool IsWebhookAddress(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.Port == 443 && uri.HostNameType == UriHostNameType.Dns && uri.Host.Contains('.') &&
        !uri.IsLoopback && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 && uri.Query.Length == 0;

    // A separate, domain-specific secret for the receiver. It cannot be used to authenticate to the API.
    public static string SigningSecret(ApiKey key) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Convert.FromHexString(key.Digest), "api-webhook-v1"u8));
}
