namespace VoiceCloning.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string Section = "RabbitMq";

    public Uri Uri { get; init; } = new("amqp://guest:guest@localhost:5672");
    public string Queue { get; init; } = "speech-jobs";

    /// <summary>How many jobs one worker runs at the same time.</summary>
    public ushort Concurrency { get; init; } = 2;
}
