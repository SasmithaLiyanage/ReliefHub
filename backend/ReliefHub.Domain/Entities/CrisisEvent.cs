using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Operational crisis tracked by ReliefHub.</summary>
public class CrisisEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public CrisisType Type { get; set; }
    public Severity Severity { get; set; }
    public CrisisStatus Status { get; set; } = CrisisStatus.Planned;
    public string? Description { get; set; }
    public int AffectedPopulation { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? District { get; set; }
    public string? Province { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
