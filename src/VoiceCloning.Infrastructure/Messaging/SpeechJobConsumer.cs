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
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: false, publisherConfirmationTrackingEnabled: false,
                consumerDispatchConcurrency: options.Value.Concurrency),
            stoppingToken);
        await channel.DeclareSpeechQueueAsync(options.Value.Queue, stoppingToken);
        await channel.BasicQosAsync(0, options.Value.Concurrency, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            await ProcessAsync(new Guid(delivery.Body.Span), stoppingToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
        };
        await channel.BasicConsumeAsync(options.Value.Queue, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("Waiting for speech jobs, {Concurrency} at a time", options.Value.Concurrency);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task ProcessAsync(Guid jobId, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SpeechJobProcessor>().ProcessAsync(jobId, ct);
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
