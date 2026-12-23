namespace VoiceCloning.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string Section = "RabbitMq";

    public Uri Uri { get; init; } = new("amqp://guest:guest@localhost:5672");

    /// <summary>How many jobs of our own engine one worker runs at the same time.</summary>
    public ushort OwnConcurrency { get; init; } = 2;

    /// <summary>How many jobs that may use external services one worker runs at the same time.</summary>
    public ushort ExternalConcurrency { get; init; } = 4;
}
