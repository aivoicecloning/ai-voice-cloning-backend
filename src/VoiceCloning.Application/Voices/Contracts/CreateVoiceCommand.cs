namespace VoiceCloning.Application.Voices;

public sealed record CreateVoiceCommand(
    Guid UserId, string Name, string Language, Stream Recording, string? Transcript, bool ConsentConfirmed);
