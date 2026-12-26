namespace VoiceCloning.Application.Gateway;

/// <param name="Recording">A link for reading.</param>
/// <param name="Adapter">A link for writing the trained voice.</param>
/// <param name="Result">A link for writing the report.</param>
public sealed record TrainingRequest(string Language, Uri Recording, Uri Adapter, Uri Result);
