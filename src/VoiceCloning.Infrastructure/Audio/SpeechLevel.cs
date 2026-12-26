using System.Runtime.InteropServices;

namespace VoiceCloning.Infrastructure.Audio;

/// <summary>Tells how much louder a quiet recording has to be. Pauses do not count, a loud recording stays as it is.</summary>
internal static class SpeechLevel
{
    private const double TargetDb = -20;
    /// <summary>Beyond this the noise of the room would become as loud as speech.</summary>
    private const double MaxGainDb = 24;
    private const double MinGainDb = 1;
    private const double SilenceDb = -60;
    /// <summary>Whatever is so much quieter than the loud parts is a pause.</summary>
    private const double PauseDb = 15;
    private const int FramesPerSecond = 10;

    /// <param name="pcm">Mono samples of 16 bits.</param>
    /// <returns>Decibels, 0 when nothing has to be changed.</returns>
    public static double FindGain(ReadOnlySpan<byte> pcm, int sampleRate)
    {
        var samples = MemoryMarshal.Cast<byte, short>(pcm[..(pcm.Length / 2 * 2)]);
        var length = sampleRate / FramesPerSecond;
        var levels = new List<double>();
        for (var start = 0; start + length <= samples.Length; start += length)
        {
            var power = 0.0;
            foreach (var sample in samples.Slice(start, length)) power += (double)sample * sample;
            power /= length * 32768.0 * 32768.0;
            var level = 10 * Math.Log10(power);
            if (level > SilenceDb) levels.Add(level);
        }

        if (levels.Count == 0) return 0;
        // Unlike an average, these do not notice a few loud clicks.
        levels.Sort();
        var loud = levels[levels.Count * 9 / 10];
        var speech = levels.FindAll(level => level >= loud - PauseDb);
        var gain = TargetDb - speech[speech.Count / 2];
        return gain < MinGainDb ? 0 : Math.Min(gain, MaxGainDb);
    }
}
