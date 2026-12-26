using System.Buffers.Binary;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VoiceCloning.Application.Voices;
using VoiceCloning.Infrastructure;

namespace VoiceCloning.Tests.Unit;

/// <summary>Needs ffmpeg on PATH.</summary>
public sealed class AudioNormalizerTests
{
    private const int Rate = 24_000;

    [Fact]
    public async Task A_quiet_voice_becomes_louder_whatever_its_pauses()
    {
        var quiet = await NormalizeAsync(second => second % 2 == 0 ? 0.01 : 0);
        Assert.InRange(LevelOf(quiet, second: 2), -21, -19);
        Assert.InRange(LevelOf(quiet, second: 4), -21, -19);
        Assert.Equal(6 * Rate, quiet.Length);
    }

    [Fact]
    public async Task A_loud_click_neither_crackles_nor_keeps_the_voice_quiet()
    {
        var samples = await NormalizeAsync(_ => 0.02, click: 0.9);
        Assert.InRange(LevelOf(samples, second: 4), -23, -18);
        Assert.True(samples.Max(Math.Abs) < 0.99);
    }

    [Theory]
    [InlineData(0.3)]
    [InlineData(0.0003)] // Noise is not a voice.
    public async Task A_loud_voice_and_silence_stay_as_they_are(double volume)
    {
        var samples = await NormalizeAsync(_ => volume);
        Assert.InRange(LevelOf(samples, second: 3) - 20 * Math.Log10(volume / Math.Sqrt(2)), -0.5, 0.5);
    }

    private static double LevelOf(double[] samples, int second) =>
        10 * Math.Log10(samples.Skip(second * Rate + Rate / 4).Take(Rate / 2).Average(s => s * s));

    /// <summary>Normalizes six seconds of a tone with the given volume of every second.</summary>
    private static async Task<double[]> NormalizeAsync(Func<int, double> volume, double click = 0)
    {
        var wav = TestAudio.CreateWav(6, Rate, i => i is >= Rate and < Rate + 48 ? click : volume(i / Rate) * Math.Sin(i * 0.08));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:Database", "Host=localhost;Database=unused")]).Build();
        await using var services = new ServiceCollection().AddLogging().AddInfrastructure(configuration).BuildServiceProvider();
        var audio = await services.GetRequiredService<IAudioNormalizer>()
            .NormalizeAsync(new MemoryStream(wav), TimeSpan.FromSeconds(30), CancellationToken.None);
        return [.. audio.Wav.Skip(44).Chunk(2).Select(b => BinaryPrimitives.ReadInt16LittleEndian(b) / 32768.0)];
    }
}
