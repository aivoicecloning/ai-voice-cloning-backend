namespace VoiceCloning.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string Section = "RabbitMq";

    public Uri Uri { get; init; } = new("amqp://guest:guest@localhost:5672");

    /// <summary>How often a worker asks the voice gateway how many recordings can be made at once.</summary>
    public TimeSpan CapacityPeriod { get; init; } = TimeSpan.FromSeconds(10);
}
