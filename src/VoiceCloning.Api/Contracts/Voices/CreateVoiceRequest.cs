using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed class CreateVoiceRequest
{
    [Required] public string Name { get; init; } = "";
    [Required] public string Language { get; init; } = "";
    [Required] public IFormFile Recording { get; init; } = null!;
    public string? Transcript { get; init; }
    public bool ConsentConfirmed { get; init; }

    public CreateVoiceCommand ToCommand(Guid userId, Stream recording) =>
        new(userId, Name, Language, recording, Transcript, ConsentConfirmed);
}
