namespace VoiceCloning.Application.Speech;

/// <param name="Language">Language to speak in; null means the language of the voice.</param>
/// <param name="ProjectId">Null means the default project.</param>
/// <param name="TextId">
/// The text of the project to voice, which gets the new words. Null means the text with the same words, or a new one.
/// </param>
/// <param name="Seed">The one of an earlier recording, to speak in the same way. Null means a new one.</param>
public sealed record CreateSpeechCommand(
    Guid VoiceId, string Text, string? Language, bool AllowExternal, Guid? ProjectId, Guid? TextId = null,
    int? Seed = null);
