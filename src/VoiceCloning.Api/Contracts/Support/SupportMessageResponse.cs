namespace VoiceCloning.Api.Contracts;

/// <param name="Images">How many there are.</param>
public sealed record SupportMessageResponse(Guid Id, string Email, string Subject, string Text, int Images, DateTimeOffset CreatedAt);
