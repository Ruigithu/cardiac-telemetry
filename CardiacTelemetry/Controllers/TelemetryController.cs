using CardiacTelemetry.Data;
using CardiacTelemetry.Models;
using CardiacTelemetry.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardiacTelemetry.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TelemetryController : ControllerBase
{

    private readonly TelemetryDbContext _db;
    private readonly TelemetryProducer _producer;
    private readonly ILogger<TelemetryController> _logger;

    public TelemetryController(
        TelemetryDbContext db,
        TelemetryProducer producer,
        ILogger<TelemetryController> logger)
    {
        _db = db;
        _producer = producer;
        _logger = logger;
    }

    [HttpPost("ingest")]
    public async Task<IActionResult> Ingest(TelemetryMessage message)
    {
        await _producer.PublishAsync(message);

        return Accepted(new { status = "queued", deviceId = message.DeviceId });
    }

    [HttpPost]
    public async Task<IActionResult> Submit(TelemetryReading reading)
    {
        reading.Id = Guid.NewGuid();

        _db.Readings.Add(reading);
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Stored reading {ReadingId} from device {DeviceId} for patient {PatientId}",
            reading.Id, reading.DeviceId, reading.PatientId);

        return CreatedAtAction(nameof(GetById), new { id = reading.Id }, reading);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var readings = await _db.Readings
            .OrderByDescending(r => r.RecordedAt)
            .Take(100)
            .ToListAsync();

        return Ok(readings);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var reading = await _db.Readings.FindAsync(id);

        if (reading is null)
        {
            return NotFound();
        }

        return Ok(reading);
    }

    [HttpGet("device/{deviceId}")]
    public async Task<IActionResult> GetByDevice(string deviceId)
    {
        var readings = await _db.Readings
            .Where(r => r.DeviceId == deviceId)
            .OrderByDescending(r => r.RecordedAt)
            .ToListAsync();

        return Ok(readings);
    }
}