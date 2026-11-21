using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Dispatch and delivery record for a resource allocation.</summary>
public class DispatchRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResourceAllocationId { get; set; }
    public string VehicleDescription { get; set; } = "";
    public string DriverName { get; set; } = "";
    public string DriverPhone { get; set; } = "";
    public DispatchStatus Status { get; set; } = DispatchStatus.Scheduled;
    public DateTime? DispatchedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public decimal? RouteDistanceKm { get; set; }
    public int? EstimatedMinutes { get; set; }
    public string? Notes { get; set; }
}
