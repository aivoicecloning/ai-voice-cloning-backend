using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

/// <summary>One of the two. Google gives an ID token to its own offer and an access token to our button.</summary>
public sealed record GoogleSignInRequest(string? IdToken, string? AccessToken);
