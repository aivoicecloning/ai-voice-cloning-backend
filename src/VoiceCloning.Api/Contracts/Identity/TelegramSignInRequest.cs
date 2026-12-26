using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

public sealed record TelegramSignInRequest([Required] string IdToken);
