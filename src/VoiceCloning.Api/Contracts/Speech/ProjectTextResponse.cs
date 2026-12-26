using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Api.Contracts;

public sealed record ProjectTextResponse(Guid Id, string? Name, string Text, DateTimeOffset CreatedAt)
{
    public static ProjectTextResponse From(ProjectText text) => new(text.Id, text.Name, text.Text, text.CreatedAt);
}
