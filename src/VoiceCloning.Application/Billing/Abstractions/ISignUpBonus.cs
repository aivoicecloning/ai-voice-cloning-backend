using Microsoft.Extensions.Options;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Application.Billing;

public interface ISignUpBonus
{
    Task GrantSignUpBonusAsync(Guid userId, CancellationToken ct);
}
