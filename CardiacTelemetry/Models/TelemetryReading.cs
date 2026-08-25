namespace CardiacTelemetry.Models
{
    public class TelemetryReading
    {
        public Guid Id { get; set; }

        public string DeviceId { get; set; } = string.Empty;

        public string PatientId { get; set; } = string.Empty;

        public DateTimeOffset RecordedAt { get; set; }

        public int HeartRate { get; set; }

        public int BatteryPercentage { get; set; }

        public string? AlertType { get; set; }


    }
}
