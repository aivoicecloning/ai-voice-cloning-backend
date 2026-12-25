using System.Buffers.Binary;
using VoiceCloning.Application.Gateway;

namespace VoiceCloning.Infrastructure.Gateway;

/// <summary>Answers with a quiet tone instead of speech. Used for development without a voice gateway.</summary>
internal sealed class StubVoiceGateway : IVoiceGateway
{
    private const int SampleRate = 16_000;
    private const double SecondsPerCharacter = 0.06;
    private const double MaxSeconds = 20;

    /// <summary>Voices speak more languages than there are translators for, as in the real gateway.</summary>
    public Task<GatewayCapabilities> GetCapabilitiesAsync(CancellationToken ct) =>
        Task.FromResult(
            new GatewayCapabilities(["en", "ru", "es", "zh", "de", "fr", "km"], ["en", "ru", "es", "zh", "de", "fr"]));

    /// <summary>Tells only Russian from the other languages.</summary>
    public Task<string> TranslateAsync(string text, string targetLanguage, CancellationToken ct)
    {
        var isRussian = text.Any(letter => letter is >= 'А' and <= 'я');
        return Task.FromResult(isRussian == (targetLanguage == "ru") ? text : $"[{targetLanguage}] {text}");
    }

    public Task<SynthesizedSpeech> SynthesizeAsync(SynthesisRequest request, CancellationToken ct)
    {
        var seconds = Math.Clamp(request.Text.Length * SecondsPerCharacter, 1, MaxSeconds);
        return Task.FromResult(new SynthesizedSpeech(CreateTone(seconds), "audio/wav", UsedFallback: false));
    }

    public Task<string> StartTrainingAsync(TrainingRequest request, CancellationToken ct) => throw NoTraining();

    public Task<TrainingStatus> GetTrainingStatusAsync(string id, CancellationToken ct) => throw NoTraining();

    public Task CancelTrainingAsync(string id, CancellationToken ct) => throw NoTraining();

    private static VoiceGatewayException NoTraining() =>
        new("training_unavailable", isTransient: true, "The stub cannot train voices.");

    private static byte[] CreateTone(double seconds)
    {
        var samples = (int)(seconds * SampleRate);
        var wav = new byte[44 + samples * 2];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), wav.Length - 8);
        "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), SampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), 16);
        "data"u8.CopyTo(wav.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), samples * 2);
        for (var i = 0; i < samples; i++)
        {
            var time = i / (double)SampleRate;
            var pulse = 0.5 + 0.5 * Math.Sin(2 * Math.PI * 2 * time);
            var value = Math.Sin(2 * Math.PI * 220 * time) * pulse * 0.15;
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2), (short)(value * short.MaxValue));
        }

        return wav;
    }
}
