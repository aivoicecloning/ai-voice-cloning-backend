using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public static class SupportLimits
{
    public const int MaxImages = 5;
    public const int MaxImageBytes = 10 * 1024 * 1024;
}
