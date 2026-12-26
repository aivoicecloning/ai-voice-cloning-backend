using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

public sealed record TextWithRecordings(ProjectText Text, IReadOnlyList<SpeechJobSummary> Recordings);
