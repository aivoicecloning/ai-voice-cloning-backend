using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VoiceCloning.Tests;

/// <summary>One visitor with their own cookies.</summary>
internal sealed class ApiClient(WebApplicationFactory<Program> factory)
{
    public HttpClient Http { get; } = factory.CreateClient();

    public async Task<JsonNode> StartSessionAsync() => await ReadAsync(await Http.PostAsync("api/session", null));

    /// <summary>Without a name it is a person who has never been here.</summary>
    public async Task<JsonNode> SignInAsync(string? account = null) => await ReadAsync(
        await Http.PostAsJsonAsync("api/session/google", new { idToken = account ?? Guid.NewGuid().ToString() }));

    public async Task<JsonNode> SignInWithTelegramAsync(long id) => await ReadAsync(
        await Http.PostAsJsonAsync("api/session/telegram", new { idToken = id.ToString() }));

    public async Task<int> GetBalanceAsync() =>
        (await ReadAsync(await Http.GetAsync("api/session")))["balance"]!.GetValue<int>();

    public Task<HttpResponseMessage> UploadVoiceAsync(byte[] recording, bool consent = true)
    {
        var file = new ByteArrayContent(recording) { Headers = { ContentType = new MediaTypeHeaderValue("audio/wav") } };
        return Http.PostAsync("api/voices", new MultipartFormDataContent
        {
            { new StringContent("My voice"), "name" },
            { new StringContent("en"), "language" },
            { new StringContent(consent ? "true" : "false"), "consentConfirmed" },
            { file, "recording", "sample.wav" },
        });
    }

    public async Task<string> CreateVoiceAsync() =>
        (await ReadAsync(await UploadVoiceAsync(TestAudio.CreateWav(seconds: 6))))["id"]!.GetValue<string>();

    public Task<HttpResponseMessage> CreateSpeechAsync(
        string voiceId, string text, string? language = null, bool allowExternal = false) =>
        Http.PostAsJsonAsync("api/speech", new { voiceId, text, language, allowExternal });

    public async Task<JsonNode> WaitUntilFinishedAsync(string jobId)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var job = await ReadAsync(await Http.GetAsync($"api/speech/{jobId}"));
            if (job["status"]!.GetValue<string>() is "completed" or "failed")
            {
                return job;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Job {jobId} did not finish.");
    }

    public static async Task<JsonNode> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {body}");
        return JsonNode.Parse(body)!;
    }

    public static async Task AssertErrorAsync(HttpResponseMessage response, int status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal((status, code), ((int)response.StatusCode, JsonDocument.Parse(body).RootElement
            .GetProperty("code").GetString()));
    }
}

internal static class TestAudio
{
    public static byte[] CreateWav(int seconds) => CreateWav(seconds, rate: 8000, _ => 0);

    /// <param name="sample">The value from -1 to 1 by the number of the sample.</param>
    public static byte[] CreateWav(int seconds, int rate, Func<int, double> sample)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var size = seconds * rate * 2;
        writer.Write("RIFF"u8);
        writer.Write(36 + size);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(size);
        for (var i = 0; i < seconds * rate; i++) writer.Write((short)Math.Round(sample(i) * short.MaxValue));
        return stream.ToArray();
    }
}
