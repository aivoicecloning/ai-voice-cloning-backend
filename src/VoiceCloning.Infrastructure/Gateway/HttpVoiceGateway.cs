using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using VoiceCloning.Application.Gateway;

namespace VoiceCloning.Infrastructure.Gateway;

/// <summary>Client of the HTTP contract described in docs/voice-gateway-contract.md.</summary>
internal sealed class HttpVoiceGateway(IHttpClientFactory clients) : IVoiceGateway
{
    public const string ClientName = "voice-gateway";
    private const string FallbackHeader = "X-Used-Fallback";
    private const string DefaultErrorCode = "generation_failed";

    public async Task<GatewayCapabilities> GetCapabilitiesAsync(CancellationToken ct)
    {
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, "v1/capabilities"), ct);
        return await ReadAsync<GatewayCapabilities>(response, ct);
    }

    public async Task<string> TranslateAsync(string text, string targetLanguage, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "v1/translations")
        {
            Content = JsonContent.Create(new { text, targetLanguage }),
        };
        using var response = await SendAsync(request, ct);
        return (await ReadAsync<Translation>(response, ct)).Text;
    }

    public async Task<SynthesizedSpeech> SynthesizeAsync(SynthesisRequest request, CancellationToken ct)
    {
        var sample = new StreamContent(request.Sample) { Headers = { ContentType = new("audio/wav") } };
        using var form = new MultipartFormDataContent
        {
            { new StringContent(request.Text), "text" },
            { new StringContent(request.Language), "language" },
            { new StringContent(request.SampleTranscript ?? ""), "sampleTranscript" },
            { new StringContent(request.AllowExternal ? "true" : "false"), "allowExternal" },
            { sample, "sample", "sample.wav" },
        };
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Post, "v1/speech") { Content = form }, ct);
        return new SynthesizedSpeech(
            await response.Content.ReadAsByteArrayAsync(ct),
            response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg",
            response.Headers.TryGetValues(FallbackHeader, out var values) && values.Contains("true"));
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            using (request)
            {
                var response = await clients.CreateClient(ClientName).SendAsync(request, ct);
                return response.IsSuccessStatusCode ? response : throw await ToExceptionAsync(response, ct);
            }
        }
        catch (HttpRequestException exception)
        {
            throw new VoiceGatewayException(
                DefaultErrorCode, isTransient: true, "The voice gateway is unreachable.", exception);
        }
        catch (OperationCanceledException exception) when (!ct.IsCancellationRequested)
        {
            throw new VoiceGatewayException(DefaultErrorCode, isTransient: true, "The voice gateway timed out.", exception);
        }
    }

    private static async Task<VoiceGatewayException> ToExceptionAsync(HttpResponseMessage response, CancellationToken ct)
    {
        using (response)
        {
            var error = await ReadErrorAsync(response, ct);
            var isTransient = (int)response.StatusCode >= 500 || response.StatusCode is HttpStatusCode.TooManyRequests;
            return new VoiceGatewayException(
                error?.Code ?? DefaultErrorCode, isTransient,
                $"The voice gateway answered {(int)response.StatusCode}: {error?.Message}");
        }
    }

    private static async Task<GatewayError?> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<GatewayError>(ct);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct) =>
        await response.Content.ReadFromJsonAsync<T>(ct)
        ?? throw new VoiceGatewayException(DefaultErrorCode, isTransient: true, "The voice gateway sent no data.");

    private sealed record Translation(string Text);

    private sealed record GatewayError(string? Code, string? Message);
}
