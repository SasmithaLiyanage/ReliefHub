using ReliefHub.Application.Interfaces;

namespace ReliefHub.Application.Common;

/// <summary>
/// Configuration-bound options for multi-constraint resource allocation scoring weights
/// (bound from configuration section <c>Logistics:AllocationWeights</c>).
/// </summary>
public class AllocationScoringOptions
{
    public const string SectionName = "Logistics:AllocationWeights";

    /// <summary>Weight for request urgency / priority score (default 0.25).</summary>
    public decimal PriorityWeight { get; set; } = 0.25m;

    /// <summary>Weight for transit proximity / distance (default 0.25).</summary>
    public decimal DistanceWeight { get; set; } = 0.25m;

    /// <summary>Weight for available stock volume and depth (default 0.20).</summary>
    public decimal StockAvailabilityWeight { get; set; } = 0.20m;

    /// <summary>Weight for perishability and restock freshness (default 0.10).</summary>
    public decimal PerishabilityWeight { get; set; } = 0.10m;

    /// <summary>Weight for warehouse workload headroom (default 0.10).</summary>
    public decimal WarehouseCapacityWeight { get; set; } = 0.10m;

    /// <summary>Weight for vulnerable household member demographics (default 0.10).</summary>
    public decimal VulnerabilityWeight { get; set; } = 0.10m;

    /// <summary>Maximum straight-line distance threshold in kilometers before penalty floor (default 50.0 km).</summary>
    public decimal MaxDistanceKm { get; set; } = 50.0m;

    /// <summary>Converts configuration values into an immutable <see cref="AllocationScoringWeights"/> record.</summary>
    public AllocationScoringWeights ToWeights() => new()
    {
        PriorityWeight          = PriorityWeight,
        DistanceWeight          = DistanceWeight,
        StockAvailabilityWeight = StockAvailabilityWeight,
        PerishabilityWeight     = PerishabilityWeight,
        WarehouseCapacityWeight = WarehouseCapacityWeight,
        VulnerabilityWeight     = VulnerabilityWeight,
        MaxDistanceKm           = MaxDistanceKm,
    };
}
