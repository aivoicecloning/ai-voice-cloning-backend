namespace VoiceCloning.Api.Infrastructure;

internal static class UploadLimits
{
    public const long VoiceSample = 20 * 1024 * 1024;
    public const long Training = 95 * 1024 * 1024;
    public const long TrainingRequest = Training + 64 * 1024; // Multipart fields and headers.
}
