using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed record VoiceResponse(Guid Id, string Name, string Language, bool IsPreset, bool IsTrained)
{
    public static VoiceResponse From(Voice voice) => new(voice.Id, voice.Name, voice.Language, voice.IsPreset, voice.AdapterKey is not null);
}
