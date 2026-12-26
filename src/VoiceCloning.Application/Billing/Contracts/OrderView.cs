namespace VoiceCloning.Application.Billing;

/// <param name="IsTest">The order waits to be confirmed without money.</param>
public sealed record OrderView(OrderState State, int Tokens, bool IsTest);
