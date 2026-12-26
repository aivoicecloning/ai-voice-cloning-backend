using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;

namespace VoiceCloning.Infrastructure.Identity;

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    public string ClientId { get; init; } = "";
}
