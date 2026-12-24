namespace VoiceCloning.Application.Voices;

public sealed class VoiceOptions
{
    public const string Section = "Voices";

    public double MinSampleSeconds { get; init; } = 5;
    public double MaxSampleSeconds { get; init; } = 30;
}
