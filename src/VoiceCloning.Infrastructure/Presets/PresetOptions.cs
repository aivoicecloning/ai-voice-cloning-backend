namespace VoiceCloning.Infrastructure.Presets;

public sealed class PresetOptions
{
    public const string Section = "Presets";

    /// <summary>A folder with voices.json and the WAV files it names.</summary>
    public string Directory { get; init; } = "presets";
}
