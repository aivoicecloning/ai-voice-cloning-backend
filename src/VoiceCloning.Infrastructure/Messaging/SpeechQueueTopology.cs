using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Infrastructure.Messaging;

internal static class SpeechQueueTopology
{
    public static string GetQueue(SpeechLane lane) => lane switch
    {
        SpeechLane.Own => "speech-jobs",
        SpeechLane.External => "speech-jobs-external",
        _ => throw new ArgumentOutOfRangeException(nameof(lane), lane, null),
    };

    public static Task DeclareSpeechQueueAsync(this IChannel channel, SpeechLane lane, CancellationToken ct) =>
        channel.QueueDeclareAsync(GetQueue(lane), durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
}
