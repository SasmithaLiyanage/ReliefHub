using System.Text;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Logistics;

/// <summary>
/// Strategy pattern: Implements multi-constraint allocation scoring that ranks warehouse
/// depot candidates by a configurable weighted combination of six factors — request priority,
/// transit distance, stock availability, perishability/freshness, warehouse capacity headroom,
/// and household vulnerability demographics — to produce explainable, deterministic rankings
/// with human-readable rationales for each allocation decision.
/// </summary>
public class MultiConstraintAllocationStrategy : IAllocationStrategy
{
    // -------------------------------------------------------------------------
    //  Perishability heuristic constants
    // -------------------------------------------------------------------------

    /// <summary>Age in days at which a perishable item is considered fully degraded (score floor).</summary>
    private const double PerishableDegradedDays = 30.0;

    /// <summary>Minimum score given to a perishable item with known but old stock.</summary>
    private const decimal PerishableMinScore = 0.3m;

    /// <summary>Score assigned when a perishable item has an unknown restock date.</summary>
    private const decimal PerishableUnknownScore = 0.5m;

    // -------------------------------------------------------------------------
    //  Warehouse capacity proxy constant
    // -------------------------------------------------------------------------

    /// <summary>
    /// Active-allocation count at which the capacity score drops to zero (proxy ceiling).
    /// No capacity field exists on <see cref="ReliefHub.Domain.Entities.Warehouse"/>;
    /// ActiveAllocationsCount from <see cref="WarehouseCandidateStock"/> is used instead.
    /// </summary>
    private const decimal CapacityFullThreshold = 20.0m;

    private readonly AllocationScoringWeights _defaultWeights;

    /// <summary>
    /// Initialises <see cref="MultiConstraintAllocationStrategy"/> with optional configuration-bound default weights.
    /// </summary>
    public MultiConstraintAllocationStrategy(AllocationScoringWeights? defaultWeights = null)
    {
        _defaultWeights = defaultWeights ?? new AllocationScoringWeights();
    }

    // =========================================================================
    //  IAllocationStrategy implementation
    // =========================================================================

    /// <summary>
    /// Evaluates every candidate depot against the six allocation constraints,
    /// scores and ranks them deterministically, detects shortages without
    /// double-counting inventory, and returns a fully explainable result.
    /// </summary>
    /// <param name="context">
    /// Context including the assistance request, household profile, requested quantity,
    /// candidate depot stock records, and configurable scoring weights.
    /// </param>
    /// <returns>
    /// A ranked <see cref="AllocationStrategyResult"/> containing scored candidates,
    /// a shortage flag, and a plain-language overall summary.
    /// </returns>
    public AllocationStrategyResult EvaluateAllocations(AllocationRequestEvaluationContext context)
    {
        // --- Guard: degenerate inputs -----------------------------------------
        if (context.RequestedQuantity <= 0 || context.CandidateDepots.Count == 0)
        {
            return BuildEmptyShortageResult(context.Request.Id, context.RequestedQuantity,
                "No candidate depots were available or the requested quantity is invalid.");
        }

        // --- Resolve effective weight sum (guard against zero-weight config) ---
        var w = context.Weights;
        decimal totalWeightSum = w.PriorityWeight + w.DistanceWeight + w.StockAvailabilityWeight
                                 + w.PerishabilityWeight + w.WarehouseCapacityWeight + w.VulnerabilityWeight;

        if (totalWeightSum <= 0m)
        {
            // Degrade gracefully: apply configured or default weights so the system still returns a ranking
            w = _defaultWeights;
            totalWeightSum = w.PriorityWeight + w.DistanceWeight + w.StockAvailabilityWeight
                           + w.PerishabilityWeight + w.WarehouseCapacityWeight + w.VulnerabilityWeight;
            if (totalWeightSum <= 0m)
            {
                w = new AllocationScoringWeights();
                totalWeightSum = 1.0m;
            }
        }

        // --- Priority sub-score (request-level, same for all candidates) ------
        decimal prioritySubScore = ComputePrioritySubScore(context.Request);

        // --- Vulnerability sub-score (household-level, same for all candidates)
        decimal vulnerabilitySubScore = ComputeVulnerabilitySubScore(context.HouseholdProfile);

        // --- Score every candidate -------------------------------------------
        var evaluations = new List<AllocationCandidateEvaluation>(context.CandidateDepots.Count);

        foreach (var candidate in context.CandidateDepots)
        {
            decimal available = candidate.InventoryItem.QuantityAvailable;

            // Candidates with zero available stock still feed shortage detection;
            // skip from the ranked list (they offer nothing allocatable).
            if (available <= 0m)
                continue;

            decimal allocatable = Math.Min(available, context.RequestedQuantity);

            // Individual sub-scores (all in [0, 1])
            decimal distanceSubScore     = ComputeDistanceSubScore(candidate.DistanceKm, w.MaxDistanceKm);
            decimal stockSubScore        = ComputeStockSubScore(available, context.RequestedQuantity);
            decimal perishabilitySubScore = ComputePerishabilitySubScore(candidate.ResourceType.IsPerishable,
                                                                          candidate.InventoryItem.LastRestockedUtc);
            decimal capacitySubScore     = ComputeCapacitySubScore(candidate.ActiveAllocationsCount);

            // Weighted total → scale to 0–100
            decimal totalScore = 100m * (
                prioritySubScore     * w.PriorityWeight          +
                distanceSubScore     * w.DistanceWeight           +
                stockSubScore        * w.StockAvailabilityWeight  +
                perishabilitySubScore * w.PerishabilityWeight     +
                capacitySubScore     * w.WarehouseCapacityWeight  +
                vulnerabilitySubScore * w.VulnerabilityWeight
            ) / totalWeightSum;

            totalScore = Math.Clamp(totalScore, 0m, 100m);

            // Constraint breakdown for frontend explainability
            var constraints = BuildConstraintBreakdown(
                candidate, available, context.RequestedQuantity, perishabilitySubScore, w.MaxDistanceKm);

            string rationale = BuildRationale(
                candidate, available, context.RequestedQuantity,
                distanceSubScore, stockSubScore, perishabilitySubScore, capacitySubScore,
                prioritySubScore, vulnerabilitySubScore, w, totalWeightSum);

            evaluations.Add(new AllocationCandidateEvaluation(
                InventoryItemId:      candidate.InventoryItem.Id,
                ResourceName:         candidate.ResourceType.Name,
                WarehouseId:          candidate.Warehouse.Id,
                WarehouseName:        candidate.Warehouse.Name,
                AvailableQuantity:    available,
                AllocatableQuantity:  allocatable,
                DistanceKm:           candidate.DistanceKm,
                EstimatedDeliveryMins: candidate.EstimatedDeliveryMinutes,
                TotalScore:           Math.Round(totalScore, 2),
                Constraints:          constraints,
                Rationale:            rationale));
        }

        // --- Deterministic sort: score DESC, distance ASC, InventoryItemId ASC -
        var ranked = evaluations
            .OrderByDescending(e => e.TotalScore)
            .ThenBy(e => e.DistanceKm)
            .ThenBy(e => e.InventoryItemId)
            .ToList();

        // --- Shortage detection (distinct InventoryItemIds, no double-counting)
        // Include ALL candidates (even zero-stock) for accurate shortage tracking.
        var seenInventoryIds = new HashSet<Guid>();
        decimal totalAllocatable = 0m;

        foreach (var candidate in context.CandidateDepots)
        {
            if (seenInventoryIds.Add(candidate.InventoryItem.Id))
            {
                decimal available = candidate.InventoryItem.QuantityAvailable;
                if (available > 0m)
                    totalAllocatable += Math.Min(available, context.RequestedQuantity);
            }
        }

        bool isShortage = totalAllocatable < context.RequestedQuantity;

        // --- Overall summary -------------------------------------------------
        string overallSummary = BuildOverallSummary(
            context.Request, ranked, totalAllocatable, context.RequestedQuantity, isShortage);

        return new AllocationStrategyResult(
            RequestId:                        context.Request.Id,
            RequestedQuantity:                context.RequestedQuantity,
            TotalAllocatableAcrossCandidates: totalAllocatable,
            IsShortage:                       isShortage,
            RankedCandidates:                 ranked.AsReadOnly(),
            OverallSummary:                   overallSummary);
    }

    // =========================================================================
    //  Sub-score computation — each returns a value in [0, 1]
    // =========================================================================

    /// <summary>
    /// Priority sub-score. Uses <see cref="AssistanceRequest.PriorityScore"/> (AI score / 100)
    /// when available; falls back to enum mapping (Critical=1.0, High=0.75, Medium=0.5, Low=0.25).
    /// </summary>
    private static decimal ComputePrioritySubScore(ReliefHub.Domain.Entities.AssistanceRequest request)
    {
        if (request.PriorityScore.HasValue)
            return Math.Clamp(request.PriorityScore.Value / 100m, 0m, 1m);

        return request.Priority switch
        {
            Priority.Critical => 1.00m,
            Priority.High     => 0.75m,
            Priority.Medium   => 0.50m,
            _                 => 0.25m   // Low
        };
    }

    /// <summary>
    /// Distance sub-score. Linear decay from 1.0 (at 0 km) to 0.0 (at or beyond MaxDistanceKm).
    /// Candidates beyond the maximum receive a score of exactly 0.
    /// </summary>
    private static decimal ComputeDistanceSubScore(decimal distanceKm, decimal maxDistanceKm)
    {
        if (maxDistanceKm <= 0m) return 1.0m;
        return Math.Max(0m, 1m - distanceKm / maxDistanceKm);
    }

    /// <summary>
    /// Stock availability sub-score. 1.0 when available quantity meets or exceeds the request;
    /// proportionally lower when stock is insufficient. Never exceeds 1.0.
    /// </summary>
    private static decimal ComputeStockSubScore(decimal available, decimal requested)
    {
        if (requested <= 0m) return 1m;
        return Math.Min(1m, available / requested);
    }

    /// <summary>
    /// Perishability / freshness sub-score.
    /// <list type="bullet">
    ///   <item>Non-perishable resource → 1.0 (no freshness concern).</item>
    ///   <item>Perishable with unknown restock date → 0.5 (conservative neutral).</item>
    ///   <item>Perishable with restock date → decays linearly from 1.0 (day 0) to
    ///         <see cref="PerishableMinScore"/> at <see cref="PerishableDegradedDays"/> days,
    ///         then stays at the floor value.</item>
    /// </list>
    /// <para>
    /// <b>Assumption:</b> <see cref="ReliefHub.Domain.Entities.InventoryItem"/> has no ExpiryDate field.
    /// Perishability is inferred from <see cref="ReliefHub.Domain.Entities.ResourceType.IsPerishable"/>
    /// and stock age via <see cref="ReliefHub.Domain.Entities.InventoryItem.LastRestockedUtc"/>.
    /// </para>
    /// </summary>
    private static decimal ComputePerishabilitySubScore(bool isPerishable, DateTime? lastRestockedUtc)
    {
        if (!isPerishable)
            return 1.0m;

        if (lastRestockedUtc is null)
            return PerishableUnknownScore;

        double ageDays = (DateTime.UtcNow - lastRestockedUtc.Value).TotalDays;
        if (ageDays <= 0) return 1.0m;

        // Linear decay: score = 1.0 - (ageDays / PerishableDegradedDays) * (1.0 - PerishableMinScore)
        double decayRange = (double)(1.0m - PerishableMinScore);
        double rawScore   = 1.0 - (ageDays / PerishableDegradedDays) * decayRange;
        return Math.Clamp((decimal)rawScore, PerishableMinScore, 1.0m);
    }

    /// <summary>
    /// Warehouse capacity sub-score using active allocation count as a workload proxy.
    /// <para>
    /// <b>Assumption:</b> <see cref="ReliefHub.Domain.Entities.Warehouse"/> has no MaxStock
    /// or capacity ceiling field. The ActiveAllocationsCount from
    /// <see cref="WarehouseCandidateStock"/> is used as a congestion proxy where
    /// <see cref="CapacityFullThreshold"/> = 20 active allocations represents a fully loaded depot.
    /// </para>
    /// Score = Max(0, 1 - activeCount / 20).
    /// </summary>
    private static decimal ComputeCapacitySubScore(int activeAllocationsCount)
    {
        return Math.Max(0m, 1m - activeAllocationsCount / CapacityFullThreshold);
    }

    /// <summary>
    /// Household vulnerability sub-score.
    /// Null household → neutral 0.5. Otherwise, each vulnerability flag
    /// (elderly / children / disabled) adds weight, yielding range [0.5, 1.0]:
    /// score = (flagCount / 3) × 0.5 + 0.5.
    /// </summary>
    private static decimal ComputeVulnerabilitySubScore(ReliefHub.Domain.Entities.HouseholdProfile? profile)
    {
        if (profile is null)
            return 0.5m;

        int flags = (profile.HasElderly ? 1 : 0)
                  + (profile.HasChildren ? 1 : 0)
                  + (profile.HasDisabledMember ? 1 : 0);

        return flags / 3.0m * 0.5m + 0.5m;
    }

    // =========================================================================
    //  Explainability helpers
    // =========================================================================

    /// <summary>
    /// Builds the <see cref="ConstraintBreakdownDto"/> for a candidate,
    /// populating all constraint slots that the frontend expects.
    /// </summary>
    private static ConstraintBreakdownDto BuildConstraintBreakdown(
        WarehouseCandidateStock candidate,
        decimal available,
        decimal requested,
        decimal perishabilitySubScore,
        decimal maxDistanceKm)
    {
        bool distanceMet    = candidate.DistanceKm <= maxDistanceKm;
        bool stockMet       = available >= requested;
        bool capacityMet    = candidate.ActiveAllocationsCount < (int)CapacityFullThreshold;
        bool perishabilityMet = !candidate.ResourceType.IsPerishable || perishabilitySubScore >= 0.5m;

        var distanceConstraint = new ConstraintValueDto(
            Value: candidate.DistanceKm,
            Met:   distanceMet,
            Label: $"{candidate.DistanceKm:0.#} km from request location");

        var stockConstraint = new ConstraintValueDto(
            Value: available,
            Met:   stockMet,
            Label: $"{available:0.##} units available (requested {requested:0.##})");

        var capacityConstraint = new ConstraintValueDto(
            Value: candidate.ActiveAllocationsCount,
            Met:   capacityMet,
            Label: $"{candidate.ActiveAllocationsCount} active allocations at depot");

        string perishabilityLabel = candidate.ResourceType.IsPerishable
            ? candidate.InventoryItem.LastRestockedUtc.HasValue
                ? $"Freshness score {perishabilitySubScore:0.##} (restocked {(DateTime.UtcNow - candidate.InventoryItem.LastRestockedUtc.Value).TotalDays:0} days ago)"
                : $"Freshness score {perishabilitySubScore:0.##} (restock date unknown)"
            : "Non-perishable resource";

        var perishabilityConstraint = new ConstraintValueDto(
            Value: perishabilitySubScore,
            Met:   perishabilityMet,
            Label: perishabilityLabel);

        return new ConstraintBreakdownDto(
            Distance:      distanceConstraint,
            Stock:         stockConstraint,
            Capacity:      capacityConstraint,
            Perishability: perishabilityConstraint,
            Vulnerability: null); // household vulnerability is request-level, not per-candidate
    }

    /// <summary>
    /// Generates a concise, human-readable rationale string highlighting the dominant
    /// scoring factors for a candidate warehouse evaluation.
    /// </summary>
    private static string BuildRationale(
        WarehouseCandidateStock candidate,
        decimal available,
        decimal requested,
        decimal distanceScore,
        decimal stockScore,
        decimal perishabilityScore,
        decimal capacityScore,
        decimal priorityScore,
        decimal vulnerabilityScore,
        AllocationScoringWeights w,
        decimal totalWeightSum)
    {
        var sb = new StringBuilder();
        sb.Append($"{candidate.Warehouse.Name} scored");

        // Collect weighted contributions to identify top factors
        var factors = new List<(string Label, decimal WeightedScore)>
        {
            ("priority",        priorityScore     * w.PriorityWeight          / totalWeightSum),
            ("proximity",       distanceScore     * w.DistanceWeight           / totalWeightSum),
            ("stock",           stockScore        * w.StockAvailabilityWeight  / totalWeightSum),
            ("freshness",       perishabilityScore * w.PerishabilityWeight     / totalWeightSum),
            ("capacity",        capacityScore     * w.WarehouseCapacityWeight  / totalWeightSum),
            ("vulnerability",   vulnerabilityScore * w.VulnerabilityWeight    / totalWeightSum),
        };

        var topFactors = factors
            .OrderByDescending(f => f.WeightedScore)
            .Take(3)
            .Select(f => f.Label)
            .ToList();

        sb.Append($" well on {string.Join(", ", topFactors)}. ");

        // Distance narrative
        sb.Append(distanceScore >= 0.8m
            ? $"Depot is {candidate.DistanceKm:0.#} km away (excellent proximity). "
            : distanceScore >= 0.5m
                ? $"Depot is {candidate.DistanceKm:0.#} km away (acceptable distance). "
                : $"Depot is {candidate.DistanceKm:0.#} km away (distant — consider alternatives). ");

        // Stock narrative
        if (available >= requested)
            sb.Append($"Full quantity ({requested:0.##} units) can be fulfilled from {available:0.##} available. ");
        else
            sb.Append($"Only {available:0.##} of {requested:0.##} requested units are available — partial supply. ");

        // Perishability narrative
        if (candidate.ResourceType.IsPerishable)
        {
            if (candidate.InventoryItem.LastRestockedUtc.HasValue)
            {
                double ageDays = (DateTime.UtcNow - candidate.InventoryItem.LastRestockedUtc.Value).TotalDays;
                sb.Append(ageDays <= 7
                    ? $"Stock is fresh (restocked {ageDays:0} days ago). "
                    : $"Stock is {ageDays:0} days old — monitor expiry. ");
            }
            else
            {
                sb.Append("Perishable resource with unknown restock date — verify before dispatch. ");
            }
        }

        // Capacity narrative
        sb.Append(candidate.ActiveAllocationsCount < 10
            ? $"Depot has low workload ({candidate.ActiveAllocationsCount} active allocations)."
            : candidate.ActiveAllocationsCount < 20
                ? $"Depot is moderately loaded ({candidate.ActiveAllocationsCount} active allocations)."
                : $"Depot is heavily loaded ({candidate.ActiveAllocationsCount} active allocations) — consider redistributing.");

        return sb.ToString().Trim();
    }

    /// <summary>
    /// Builds a plain-language overall summary of the allocation strategy result.
    /// </summary>
    private static string BuildOverallSummary(
        ReliefHub.Domain.Entities.AssistanceRequest request,
        IReadOnlyList<AllocationCandidateEvaluation> ranked,
        decimal totalAllocatable,
        decimal requested,
        bool isShortage)
    {
        var sb = new StringBuilder();

        sb.Append($"Allocation evaluation for request {request.ReferenceNumber} " +
                  $"({request.Priority} priority, {requested:0.##} units requested): ");

        if (ranked.Count == 0)
        {
            sb.Append("No eligible candidates found. Full shortage declared.");
            return sb.ToString();
        }

        sb.Append($"{ranked.Count} candidate depot(s) evaluated. ");

        var top = ranked[0];
        sb.Append($"Top recommendation: {top.WarehouseName} " +
                  $"(score {top.TotalScore:0.##}/100, {top.DistanceKm:0.#} km, " +
                  $"{top.AllocatableQuantity:0.##} units allocatable). ");

        if (isShortage)
        {
            decimal shortfall = requested - totalAllocatable;
            sb.Append($"Shortage detected — combined available stock ({totalAllocatable:0.##}) " +
                      $"is {shortfall:0.##} units short. Consider partner requests or reallocation.");
        }
        else
        {
            sb.Append($"Full quantity can be satisfied from available stock ({totalAllocatable:0.##} units across all candidates).");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Constructs a shortage-only result for guard-clause early exits.
    /// </summary>
    private static AllocationStrategyResult BuildEmptyShortageResult(
        Guid requestId, decimal requestedQuantity, string reason)
    {
        return new AllocationStrategyResult(
            RequestId:                        requestId,
            RequestedQuantity:                requestedQuantity,
            TotalAllocatableAcrossCandidates: 0m,
            IsShortage:                       true,
            RankedCandidates:                 Array.Empty<AllocationCandidateEvaluation>(),
            OverallSummary:                   reason);
    }
}
