using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Billing;

/// <param name="IsTest">The order waits to be confirmed without money.</param>
public sealed record OrderView(OrderState State, int Tokens, bool IsTest);
