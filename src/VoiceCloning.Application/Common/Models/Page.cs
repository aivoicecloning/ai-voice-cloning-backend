namespace VoiceCloning.Application.Common;

public sealed record Page<T>(IReadOnlyList<T> Items, int Total);
