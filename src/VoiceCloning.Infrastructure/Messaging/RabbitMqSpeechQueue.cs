using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Infrastructure.Messaging;

internal sealed class RabbitMqSpeechQueue(IOptions<RabbitMqOptions> options) : ISpeechQueue, IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public Task EnqueueAsync(SpeechLane lane, Guid jobId, CancellationToken ct) => UseChannelAsync(async channel =>
    {
        await channel.BasicPublishAsync(
            exchange: "", routingKey: SpeechQueueTopology.GetQueue(lane), mandatory: true,
            basicProperties: new BasicProperties { Persistent = true }, body: jobId.ToByteArray(), cancellationToken: ct);
        return true;
    }, ct);

    public Task<bool> IsEmptyAsync(SpeechLane lane, CancellationToken ct) => UseChannelAsync(
        async channel => await channel.MessageCountAsync(SpeechQueueTopology.GetQueue(lane), ct) == 0, ct);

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

    /// <summary>A channel must not be used by several threads at once.</summary>
    private async Task<T> UseChannelAsync<T>(Func<IChannel, Task<T>> use, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            return await use(await GetChannelAsync(ct));
        }
        finally
        {
            _lock.Release();
        }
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
        foreach (var lane in Enum.GetValues<SpeechLane>())
        {
            await _channel.DeclareSpeechQueueAsync(lane, ct);
        }

        return _channel;
    }
}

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
