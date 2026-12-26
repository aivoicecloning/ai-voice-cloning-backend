using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Identity;

public sealed class RetentionOptions
{
    public const string Section = "Retention";

    public int GuestDays { get; init; } = 30;
}
