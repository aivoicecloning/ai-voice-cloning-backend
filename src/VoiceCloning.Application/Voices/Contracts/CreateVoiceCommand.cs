using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public sealed record CreateVoiceCommand(
    Guid UserId, string Name, string Language, Stream Recording, string? Transcript, bool ConsentConfirmed);
