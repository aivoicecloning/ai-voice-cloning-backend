using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Infrastructure.Messaging;

/// <summary>
/// Takes a job from the queue only when the voice gateway can make one more recording. The others stay in the queue, in
/// the order in which they came.
/// </summary>
public sealed class SpeechJobConsumer(
    IServiceScopeFactory scopes, IOptions<RabbitMqOptions> options, IOptions<SpeechOptions> speech, TimeProvider clock,
    ILogger<SpeechJobConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan IdleDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan CapacityTimeout = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<Guid, byte> _running = new();

    /// <summary>One until the gateway has answered, and the last answer while it is silent.</summary>
    private volatile int _capacity = 1;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await ConnectAsync(stoppingToken);
        await Task.WhenAll(
            TakeJobsAsync(connection, stoppingToken),
            RepeatAsync(options.Value.CapacityPeriod, UpdateCapacityAsync, stoppingToken),
            RepeatAsync(speech.Value.HeartbeatEvery, MarkAliveAsync, stoppingToken));
    }

    private async Task TakeJobsAsync(IConnection connection, CancellationToken ct)
    {
        IChannel? channel = null;
        try
        {
            while (true)
            {
                try
                {
                    if (channel is not { IsOpen: true })
                    {
                        if (channel is not null)
                        {
                            await channel.DisposeAsync();
                        }

                        channel = await connection.CreateChannelAsync(cancellationToken: ct);
                        await channel.DeclareSpeechQueueAsync(ct);
                    }

                    if (_running.Count >= _capacity || !await TryTakeJobAsync(channel, ct))
                    {
                        await Task.Delay(IdleDelay, ct);
                    }
                }
                catch (Exception exception) when (!ct.IsCancellationRequested)
                {
                    logger.LogWarning("Could not take a speech job: {Reason}", exception.Message);
                    await Task.Delay(ReconnectDelay, ct);
                }
            }
        }
        finally
        {
            if (channel is not null)
            {
                await channel.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// The message is gone at once: the database knows the state of the job, and the recovery pass finds a lost one.
    /// </summary>
    private async Task<bool> TryTakeJobAsync(IChannel channel, CancellationToken ct)
    {
        if (await channel.BasicGetAsync(SpeechQueueTopology.Queue, autoAck: true, ct) is not { } message)
        {
            return false;
        }

        var jobId = new Guid(message.Body.Span);

        // A second message about the same job has nothing to add.
        if (_running.TryAdd(jobId, 0))
        {
            _ = Task.Run(() => ProcessAsync(jobId, ct), CancellationToken.None);
        }

        return true;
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
            logger.LogError(exception, "Speech job {JobId} crashed", jobId);
        }
        finally
        {
            _running.TryRemove(jobId, out _);
        }
    }

    private async Task UpdateCapacityAsync(IServiceProvider services, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(CapacityTimeout);
        var capacity = Math.Max(1, await services.GetRequiredService<IGatewayCapacity>().GetCapacityAsync(timeout.Token));
        if (capacity != _capacity)
        {
            logger.LogInformation("Making {Capacity} recordings at a time instead of {Previous}", capacity, _capacity);
            _capacity = capacity;
        }
    }

    private async Task MarkAliveAsync(IServiceProvider services, CancellationToken ct)
    {
        var jobs = _running.Keys;
        if (jobs.Count > 0)
        {
            await services.GetRequiredService<ISpeechHeartbeat>().MarkAliveAsync([.. jobs], clock.GetUtcNow(), ct);
        }
    }

    /// <summary>A failure is logged and the work is repeated after the next pause.</summary>
    private async Task RepeatAsync(
        TimeSpan period, Func<IServiceProvider, CancellationToken, Task> work, CancellationToken ct)
    {
        while (true)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await work(scope.ServiceProvider, ct);
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("{Work} failed: {Reason}", work.Method.Name, exception.Message);
            }

            await Task.Delay(period, ct);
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
