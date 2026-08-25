using CardiacTelemetry.Models;
using Microsoft.EntityFrameworkCore;


namespace CardiacTelemetry.Data;

public class TelemetryDbContext : DbContext
{
    public TelemetryDbContext(DbContextOptions<TelemetryDbContext> options)
        : base(options)
    {
    }

    public DbSet<TelemetryReading> Readings => Set<TelemetryReading>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TelemetryReading>(entity =>
        {
            entity.HasKey(r => r.Id);

            entity.Property(r => r.DeviceId)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(r => r.PatientId)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.HasIndex(r => r.DeviceId);
            entity.HasIndex(r => r.RecordedAt);
        });
    }
}