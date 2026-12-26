namespace VoiceCloning.Application.Support;

/// <param name="Email">Needed when the account has none.</param>
public sealed record NewSupportMessage(string Subject, string Text, string? Email, IReadOnlyList<Stream> Images);
