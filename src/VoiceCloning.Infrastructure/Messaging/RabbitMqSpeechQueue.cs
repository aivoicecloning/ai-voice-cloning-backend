using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Infrastructure.Messaging;

internal sealed class RabbitMqSpeechQueue(IOptions<RabbitMqOptions> options) : ISpeechQueue, IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task EnqueueAsync(Guid jobId, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var channel = await GetChannelAsync(ct);
            await channel.BasicPublishAsync(
                exchange: "", routingKey: options.Value.Queue, mandatory: true,
                basicProperties: new BasicProperties { Persistent = true }, body: jobId.ToByteArray(),
                cancellationToken: ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _lock.Dispose();
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        _connection ??= await new ConnectionFactory { Uri = options.Value.Uri }.CreateConnectionAsync(ct);

        // With confirmations a publish completes only after the broker has taken responsibility for the message.
        _channel = await _connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        await _channel.DeclareSpeechQueueAsync(options.Value.Queue, ct);
        return _channel;
    }
}

internal static class SpeechQueueTopology
{
    public static Task DeclareSpeechQueueAsync(this IChannel channel, string queue, CancellationToken ct) =>
        channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
}
