namespace VoiceCloning.Application.Speech;

/// <param name="Again">Also voices the texts that already have recordings.</param>
/// <param name="Seed">For all the texts. Null means a new one for each.</param>
public sealed record VoiceTextsCommand(
    IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool AllowExternal, bool Again, int? Seed = null);
