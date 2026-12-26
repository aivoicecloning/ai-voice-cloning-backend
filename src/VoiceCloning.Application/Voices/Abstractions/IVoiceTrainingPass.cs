using System.Text.Json;
using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public interface IVoiceTrainingPass : IBackgroundPass;
