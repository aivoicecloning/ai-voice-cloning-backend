using RabbitMQ.Client;

namespace VoiceCloning.Infrastructure.Messaging;

internal static class SpeechQueueTopology
{
    public const string Queue = "speech-jobs";

    public static Task DeclareSpeechQueueAsync(this IChannel channel, CancellationToken ct) =>
        channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
}
