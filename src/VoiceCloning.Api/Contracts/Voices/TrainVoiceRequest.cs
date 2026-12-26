using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed class TrainVoiceRequest
{
    [Required] public IFormFile Recording { get; init; } = null!;
    public bool ConsentConfirmed { get; init; }
}
