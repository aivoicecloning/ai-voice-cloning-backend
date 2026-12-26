using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Billing;

public enum OrderState
{
    Pending,
    Paid,

    /// <summary>The last attempt to pay was refused. The person can try again.</summary>
    Refused,
}
