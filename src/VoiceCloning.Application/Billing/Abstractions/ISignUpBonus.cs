namespace VoiceCloning.Application.Billing;

public interface ISignUpBonus
{
    Task GrantSignUpBonusAsync(Guid userId, CancellationToken ct);
}
