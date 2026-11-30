using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Application.Interfaces;

/// <summary>
/// Configurable weights for multi-constraint allocation scoring.
/// Values represent percentage contributions (defaulting to 1.0 / 100% total).
/// </summary>
public record AllocationScoringWeights
{
    /// <summary>Weight for request urgency / priority score (default 25%).</summary>
    public decimal PriorityWeight { get; init; } = 0.25m;

    /// <summary>Weight for transit proximity / distance (default 25%).</summary>
    public decimal DistanceWeight { get; init; } = 0.25m;

    /// <summary>Weight for available stock volume and depth (default 20%).</summary>
    public decimal StockAvailabilityWeight { get; init; } = 0.20m;

    /// <summary>Weight for perishability and restock freshness (default 10%).</summary>
    public decimal PerishabilityWeight { get; init; } = 0.10m;

    /// <summary>Weight for warehouse workload and capacity headroom (default 10%).</summary>
    public decimal WarehouseCapacityWeight { get; init; } = 0.10m;

    /// <summary>Weight for vulnerable household member demographics (default 10%).</summary>
    public decimal VulnerabilityWeight { get; init; } = 0.10m;

    /// <summary>Maximum acceptable straight-line distance in kilometers before severe penalization (default 50 km).</summary>
    public decimal MaxDistanceKm { get; init; } = 50.0m;
}

/// <summary>
/// Candidate warehouse and inventory stock evaluated for an assistance request.
/// </summary>
public record WarehouseCandidateStock(
    Warehouse Warehouse,
    InventoryItem InventoryItem,
    ResourceType ResourceType,
    decimal DistanceKm,
    int EstimatedDeliveryMinutes,
    int ActiveAllocationsCount);

/// <summary>
/// Context parameters passed into the allocation strategy for constraint evaluation.
/// </summary>
public record AllocationRequestEvaluationContext(
    AssistanceRequest Request,
    HouseholdProfile? HouseholdProfile,
    decimal RequestedQuantity,
    IReadOnlyList<WarehouseCandidateStock> CandidateDepots,
    AllocationScoringWeights Weights);

/// <summary>
/// Evaluation result and explainable scoring for a single candidate warehouse.
/// </summary>
public record AllocationCandidateEvaluation(
    Guid InventoryItemId,
    string ResourceName,
    Guid WarehouseId,
    string WarehouseName,
    decimal AvailableQuantity,
    decimal AllocatableQuantity,
    decimal DistanceKm,
    int EstimatedDeliveryMins,
    decimal TotalScore,
    ConstraintBreakdownDto Constraints,
    string Rationale);

/// <summary>
/// Comprehensive outcome of allocation strategy execution for an assistance request.
/// </summary>
public record AllocationStrategyResult(
    Guid RequestId,
    decimal RequestedQuantity,
    decimal TotalAllocatableAcrossCandidates,
    bool IsShortage,
    IReadOnlyList<AllocationCandidateEvaluation> RankedCandidates,
    string OverallSummary);

/// <summary>
/// Strategy pattern: Evaluates multi-factor constraints (priority, distance, stock,
/// perishability, capacity, vulnerability) to rank depot options with explainable rationales.
/// </summary>
public interface IAllocationStrategy
{
    /// <summary>
    /// Evaluates candidate depots against assistance request constraints and returns ranked options.
    /// </summary>
    AllocationStrategyResult EvaluateAllocations(AllocationRequestEvaluationContext context);
}
