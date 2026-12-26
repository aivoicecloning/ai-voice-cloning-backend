using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <param name="Version">Another one after every change of the texts or the recordings of the project.</param>
public sealed record ProjectInList(Project Project, long Version);
