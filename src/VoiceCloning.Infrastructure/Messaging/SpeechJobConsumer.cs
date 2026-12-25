using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Infrastructure.Messaging;

public sealed class SpeechJobConsumer(
    IServiceScopeFactory scopes, IOptions<RabbitMqOptions> options, ILogger<SpeechJobConsumer> logger)
    : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await ConnectAsync(stoppingToken);
        await using var own = await ConsumeAsync(
            connection, SpeechLane.Own, options.Value.OwnConcurrency, stoppingToken);
        await using var external = await ConsumeAsync(
            connection, SpeechLane.External, options.Value.ExternalConcurrency, stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task<IChannel> ConsumeAsync(
        IConnection connection, SpeechLane lane, ushort concurrency, CancellationToken stoppingToken)
    {
        var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: false, publisherConfirmationTrackingEnabled: false,
                consumerDispatchConcurrency: concurrency),
            stoppingToken);
        await channel.DeclareSpeechQueueAsync(lane, stoppingToken);
        await channel.BasicQosAsync(0, concurrency, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            await ProcessAsync(new Guid(delivery.Body.Span), stoppingToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
        };
        await channel.BasicConsumeAsync(SpeechQueueTopology.GetQueue(lane), autoAck: false, consumer, stoppingToken);
        logger.LogInformation("Waiting for speech jobs in lane {Lane}, {Concurrency} at a time", lane, concurrency);
        return channel;
    }

    private async Task ProcessAsync(Guid jobId, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISpeechJobProcessor>().ProcessAsync(jobId, ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // The job stays in the database, where the recovery pass finds it, so the message is not redelivered.
            logger.LogError(exception, "Speech job {JobId} crashed", jobId);
        }
    }

    private async Task<IConnection> ConnectAsync(CancellationToken ct)
    {
        var factory = new ConnectionFactory { Uri = options.Value.Uri };
        while (true)
        {
            try
            {
                return await factory.CreateConnectionAsync(ct);
            }
            catch (BrokerUnreachableException exception)
            {
                logger.LogWarning("RabbitMQ is not reachable yet: {Reason}", exception.Message);
                await Task.Delay(ReconnectDelay, ct);
            }
        }
    }
}
