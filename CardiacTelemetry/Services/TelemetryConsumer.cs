using System.Text.Json;
using CardiacTelemetry.Data;
using CardiacTelemetry.Models;
using Confluent.Kafka;

namespace CardiacTelemetry.Services;

public class TelemetryConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TelemetryConsumer> _logger;

    public TelemetryConsumer(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<TelemetryConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = _configuration["Kafka:BootstrapServers"],
            GroupId = _configuration["Kafka:ConsumerGroup"],
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        };

        var topic = _configuration["Kafka:TelemetryTopic"]!;

        using var consumer = new ConsumerBuilder<string, string>(config).Build();
        consumer.Subscribe(topic);

        _logger.LogInformation("Consumer started, subscribed to {Topic}", topic);

        await Task.Run(async () =>
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var result = consumer.Consume(stoppingToken);

                    if (result?.Message is null)
                    {
                        continue;
                    }

                    await ProcessMessageAsync(result.Message.Value);

                    consumer.Commit(result);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to process message");
                }
            }

            consumer.Close();
        }, stoppingToken);
    }

    private async Task ProcessMessageAsync(string payload)
    {
        var message = JsonSerializer.Deserialize<TelemetryMessage>(payload);

        if (message is null)
        {
            _logger.LogWarning("Received message that could not be deserialised");
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TelemetryDbContext>();

        var reading = new TelemetryReading
        {
            Id = Guid.NewGuid(),
            DeviceId = message.DeviceId,
            PatientId = message.PatientId,
            RecordedAt = message.RecordedAt,
            HeartRate = message.HeartRate,
            BatteryPercentage = message.BatteryPercentage,
            AlertType = message.AlertType
        };

        db.Readings.Add(reading);
        await db.SaveChangesAsync();

        _logger.LogInformation(
            "Persisted reading {ReadingId} from device {DeviceId}",
            reading.Id, reading.DeviceId);
    }
}