using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

public sealed class TrainVoiceRequest
{
    [Required] public IFormFile Recording { get; init; } = null!;
    public bool ConsentConfirmed { get; init; }
}
