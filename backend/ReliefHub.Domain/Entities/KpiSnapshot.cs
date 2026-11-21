namespace ReliefHub.Domain.Entities;

/// <summary>Point-in-time operational KPI captured for a crisis or the whole system.</summary>
public class KpiSnapshot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? CrisisEventId { get; set; }
    public string MetricName { get; set; } = "";
    public decimal Value { get; set; }
    public string? DimensionJson { get; set; }
}
