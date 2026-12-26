namespace VoiceCloning.Api.Contracts;

/// <summary>One of the two. Google gives an ID token to its own offer and an access token to our button.</summary>
public sealed record GoogleSignInRequest(string? IdToken, string? AccessToken);
