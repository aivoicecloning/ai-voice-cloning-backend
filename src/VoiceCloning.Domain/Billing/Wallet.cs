namespace VoiceCloning.Domain.Billing;

public sealed class Wallet
{
    private Wallet() { }

    public Wallet(Guid userId) => UserId = userId;

    public Guid UserId { get; private set; }
    public int Balance { get; private set; }
}
