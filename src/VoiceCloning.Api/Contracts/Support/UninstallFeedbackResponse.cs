namespace VoiceCloning.Api.Contracts;

public sealed record UninstallFeedbackResponse(Guid Id, string Text, string? Locale, DateTimeOffset CreatedAt);
