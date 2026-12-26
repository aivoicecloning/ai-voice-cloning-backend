namespace VoiceCloning.Api.Contracts;

/// <param name="Country">Two letters, or null when it is not known.</param>
public sealed record RegionResponse(string? Country);
