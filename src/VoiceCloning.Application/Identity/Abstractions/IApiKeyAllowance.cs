using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Identity;

internal interface IApiKeyAllowance
{
    Task RequireKeyTokensAsync(Guid userId, int cost, CancellationToken ct);
}
