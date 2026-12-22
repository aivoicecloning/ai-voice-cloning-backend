namespace VoiceCloning.Application.Voices;

public sealed class VoiceOptions
{
    public const string Section = "Voices";

    public int MaxVoicesPerUser { get; init; } = 20;
    public double MinSampleSeconds { get; init; } = 5;
    public double MaxSampleSeconds { get; init; } = 30;
}
