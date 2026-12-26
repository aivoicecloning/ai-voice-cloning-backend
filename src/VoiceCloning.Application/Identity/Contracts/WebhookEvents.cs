using System.Text.Json;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public static class WebhookEvents
{
    public const string SpeechCompleted = "speech.completed";
    public const string SpeechFailed = "speech.failed";
    public const string VoiceTrainingCompleted = "voice_training.completed";
    public const string VoiceTrainingFailed = "voice_training.failed";
    public const string VoiceTrainingCancelled = "voice_training.cancelled";
}
