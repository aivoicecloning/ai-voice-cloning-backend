using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <summary>Enough to show a recording in a list.</summary>
public sealed record SpeechJobSummary(
    Guid Id, Guid TextId, string VoiceName, string Language, SpeechJobStatus Status, DateTimeOffset CreatedAt);
