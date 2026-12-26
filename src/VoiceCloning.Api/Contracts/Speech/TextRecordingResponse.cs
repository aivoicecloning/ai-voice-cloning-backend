using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Api.Contracts;

public sealed record TextRecordingResponse(
    Guid Id, string VoiceName, string Language, SpeechJobStatus Status, DateTimeOffset CreatedAt);
