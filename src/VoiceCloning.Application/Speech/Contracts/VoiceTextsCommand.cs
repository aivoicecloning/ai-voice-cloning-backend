namespace VoiceCloning.Application.Speech;

/// <param name="Again">Also voices the texts that already have recordings.</param>
public sealed record VoiceTextsCommand(
    IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool AllowExternal, bool Again);
