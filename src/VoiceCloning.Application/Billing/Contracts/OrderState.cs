namespace VoiceCloning.Application.Billing;

public enum OrderState
{
    Pending,
    Paid,

    /// <summary>The last attempt to pay was refused. The person can try again.</summary>
    Refused,
}
