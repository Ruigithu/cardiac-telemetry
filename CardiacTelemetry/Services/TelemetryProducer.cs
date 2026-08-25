using System.Text.Json;
using CardiacTelemetry.Models;
using Confluent.Kafka;

namespace CardiacTelemetry.Services;

public class TelemetryProducer : IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly string _topic;
    private readonly ILogger<TelemetryProducer> _logger;

    public TelemetryProducer(
        IConfiguration configuration,
        ILogger<TelemetryProducer> logger)
    {
        _logger = logger;
        _topic = configuration["Kafka:TelemetryTopic"]!;

        var config = new ProducerConfig
        {
            BootstrapServers = configuration["Kafka:BootstrapServers"],
            Acks = Acks.All,
            EnableIdempotence = true
        };

        _producer = new ProducerBuilder<string, string>(config).Build();
    }

    public async Task PublishAsync(TelemetryMessage message)
    {
        var payload = JsonSerializer.Serialize(message);

        var kafkaMessage = new Message<string, string>
        {
            Key = message.DeviceId,
            Value = payload
        };

        var result = await _producer.ProduceAsync(_topic, kafkaMessage);

        _logger.LogInformation(
            "Published reading for device {DeviceId} to partition {Partition} at offset {Offset}",
            message.DeviceId, result.Partition.Value, result.Offset.Value);
    }

    public void Dispose()
    {
        _producer.Flush(TimeSpan.FromSeconds(5));
        _producer.Dispose();
    }
}