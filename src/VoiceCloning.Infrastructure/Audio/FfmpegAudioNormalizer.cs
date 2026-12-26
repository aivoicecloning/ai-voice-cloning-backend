using System.Diagnostics;
using System.Globalization;
using VoiceCloning.Application.Voices;

namespace VoiceCloning.Infrastructure.Audio;

internal sealed class FfmpegAudioNormalizer : IAudioNormalizer
{
    private const int SampleRate = 24_000;
    private const int BytesPerSample = 2;
    private const int WavHeaderBytes = 44;

    // Uploads are untrusted. Without this list ffmpeg would also open playlists, which can point at local files.
    private const string AllowedFormats = "wav,mp3,mov,matroska,ogg,flac,aac";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task<NormalizedAudio> NormalizeAsync(Stream input, TimeSpan maxDuration, CancellationToken ct)
    {
        var directory = Directory.CreateTempSubdirectory("voice-").FullName;
        try
        {
            var source = Path.Combine(directory, "input");
            var target = Path.Combine(directory, "output.wav");
            await using (var file = File.Create(source))
            {
                await input.CopyToAsync(file, ct);
            }

            await ConvertAsync(source, target, maxDuration, filter: null, ct);
            var wav = await File.ReadAllBytesAsync(target, ct);
            var gain = SpeechLevel.FindGain(wav.AsSpan(Math.Min(WavHeaderBytes, wav.Length)), SampleRate);
            if (gain > 0)
            {
                // The limiter keeps loud words and clicks from crackling.
                var filter = string.Create(CultureInfo.InvariantCulture, $"volume={gain:F1}dB,alimiter=limit=0.9:level=false");
                await ConvertAsync(source, target, maxDuration, filter, ct);
                wav = await File.ReadAllBytesAsync(target, ct);
            }

            var seconds = (wav.Length - WavHeaderBytes) / (double)(SampleRate * BytesPerSample);
            return new NormalizedAudio(wav, TimeSpan.FromSeconds(Math.Max(seconds, 0)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task ConvertAsync(string source, string target, TimeSpan maxDuration, string? filter, CancellationToken ct)
    {
        string[] filters = filter == null ? [] : ["-af", filter];
        string[] arguments =
        [
            "-v", "error", "-nostdin", "-y", "-format_whitelist", AllowedFormats, "-protocol_whitelist", "file",
            "-i", source, "-t", maxDuration.TotalSeconds.ToString(CultureInfo.InvariantCulture),
            .. filters, "-vn", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact",
            "-ac", "1", "-ar", SampleRate.ToString(CultureInfo.InvariantCulture), "-c:a", "pcm_s16le", target,
        ];
        using var process = Process.Start(new ProcessStartInfo("ffmpeg", arguments) { RedirectStandardError = true })
            ?? throw new InvalidOperationException("ffmpeg did not start.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            var error = await process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            if (process.ExitCode != 0)
            {
                throw new InvalidAudioException(error.Trim());
            }
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            ct.ThrowIfCancellationRequested();
            throw new InvalidAudioException("The conversion took too long.");
        }
    }
}
