using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed record CreateSpeechRequest(
    Guid VoiceId, [Required] string Text, string? Language, bool AllowExternal, Guid? ProjectId, Guid? TextId);
