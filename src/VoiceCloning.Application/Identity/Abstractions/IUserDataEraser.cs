using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Analytics;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Support;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Application.Identity;

public interface IUserDataEraser
{
    Task EraseAsync(Guid userId, CancellationToken ct);
}
