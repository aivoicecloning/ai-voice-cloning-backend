using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed record ProjectTextResponse(Guid Id, string? Name, string Text, DateTimeOffset CreatedAt)
{
    public static ProjectTextResponse From(ProjectText text) => new(text.Id, text.Name, text.Text, text.CreatedAt);
}
