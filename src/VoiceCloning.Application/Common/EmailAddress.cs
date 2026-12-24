using System.Net.Mail;

namespace VoiceCloning.Application.Common;

internal static class EmailAddress
{
    private const int MaxLength = 254;

    public static bool IsValid(string? value) =>
        value is { Length: <= MaxLength } && MailAddress.TryCreate(value, out var address)
        && address.Address == value && address.Host.Contains('.');
}
