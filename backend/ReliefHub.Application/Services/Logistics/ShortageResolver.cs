using System.Text;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Application.Services.Logistics;

// ============================================================
//  Module C–specific supporting types
// ============================================================

/// <summary>
/// One allocation segment drawn from a single warehouse during multi-source resolution.
/// Multiple segments per request support future creation of individual
/// <c>ResourceAllocation</c> records and <c>AlternativeOfAllocationId</c> FK relationships.
/// </summary>
public record SourceAllocationSegment(
    /// <summary>InventoryItem from which stock was consumed in the in-memory ledger.</summary>
    Guid InventoryItemId,
    /// <summary>Warehouse that holds this inventory item.</summary>
    Guid WarehouseId,
    /// <summary>Display name of the warehouse (for explanations and DTO mapping).</summary>
    string WarehouseName,
    /// <summary>Units consumed from the ledger balance for this segment.</summary>
    decimal QuantityConsumed);

/// <summary>
/// One competing assistance request fed into the ShortageResolver.
/// Carries all data the resolver needs without touching the database.
/// </summary>
public record ShortageResolverRequest
{
    /// <summary>Assistance request identifier. Must be unique across the batch.</summary>
    public required Guid RequestId { get; init; }

    /// <summary>Requested quantity of the contested resource. Must be &gt; 0.</summary>
    public required decimal RequestedQuantity { get; init; }

    /// <summary>
    /// Effective priority score (0–100). Used for queue ordering.
    /// Callers should supply <c>AssistanceRequest.PriorityScore</c> when present,
    /// otherwise derive from the <c>Priority</c> enum (Critical=100, High=75, Medium=50, Low=25).
    /// </summary>
    public required decimal PriorityScore { get; init; }

    /// <summary>Human-readable reference label for diagnostics (e.g., ReferenceNumber).</summary>
    public required string ReferenceLabel { get; init; }

    /// <summary>
    /// All candidate warehouse stocks pre-fetched for this request.
    /// The same <see cref="InventoryItem"/> ID may appear across multiple requests —
    /// the resolver's shared stock ledger prevents double-allocation.
    /// </summary>
    public required IReadOnlyList<WarehouseCandidateStock> CandidateDepots { get; init; }

    /// <summary>
    /// Full <see cref="AssistanceRequest"/> entity — required to invoke
    /// <see cref="IAllocationStrategy.EvaluateAllocations"/> for scored candidate ranking.
    /// When null, the resolver falls back to a ledger-balance / distance sort.
    /// </summary>
    public AssistanceRequest? AssistanceRequest { get; init; }

    /// <summary>
    /// Optional household profile used by the allocation strategy vulnerability factor.
    /// May be null when no profile is linked to the request.
    /// </summary>
    public HouseholdProfile? HouseholdProfile { get; init; }

    /// <summary>
    /// Custom scoring weights for the allocation strategy. When null, strategy defaults apply.
    /// </summary>
    public AllocationScoringWeights? ScoringWeights { get; init; }
}

/// <summary>
/// Resolution outcome for a single request produced by <see cref="ShortageResolver"/>.
/// </summary>
public record ShortageResolverOutcome(
    /// <summary>Assistance request identifier.</summary>
    Guid RequestId,
    /// <summary>Human-readable reference label.</summary>
    string ReferenceLabel,
    /// <summary>Total quantity confirmed allocatable across all selected warehouse segments.</summary>
    decimal AllocatedQuantity,
    /// <summary>Remaining quantity not satisfiable from available stock after multi-warehouse allocation.</summary>
    decimal UnmetQuantity,
    /// <summary>True when AllocatedQuantity &gt; 0 but &lt; RequestedQuantity.</summary>
    bool IsPartial,
    /// <summary>True when AllocatedQuantity equals zero (complete shortage).</summary>
    bool IsFullShortage,
    /// <summary>
    /// All warehouse segments from which stock was drawn in ranked order.
    /// Each segment corresponds to one future <c>ResourceAllocation</c> record.
    /// Empty when no stock was available.
    /// </summary>
    IReadOnlyList<SourceAllocationSegment> AllocationSegments,
    /// <summary>
    /// Convenience accessor: InventoryItemId of the highest-scored primary segment.
    /// Null when no allocation was made.
    /// </summary>
    Guid? PrimaryInventoryItemId,
    /// <summary>
    /// Convenience accessor: WarehouseId of the primary segment.
    /// Null when no allocation was made.
    /// </summary>
    Guid? PrimaryWarehouseId,
    /// <summary>
    /// Proposed alternative fulfillment options for unmet portions of the request.
    /// Only suggests inventory not already consumed in the current batch run.
    /// Empty when fully satisfied.
    /// </summary>
    IReadOnlyList<ShortageAlternativeDto> ProposedAlternatives,
    /// <summary>Plain-language explanation of this resolution decision.</summary>
    string Explanation);

/// <summary>
/// Complete output of a <see cref="ShortageResolver"/> batch resolution run.
/// </summary>
public record ShortageResolutionResult(
    /// <summary>ResourceType being resolved.</summary>
    Guid ResourceTypeId,
    /// <summary>Display name of the resource type.</summary>
    string ResourceTypeName,
    /// <summary>Total stock available across all distinct inventory items before any allocation.</summary>
    decimal TotalAvailableStock,
    /// <summary>Sum of all valid requested quantities across competing requests.</summary>
    decimal TotalDemandRequested,
    /// <summary>Sum of allocatable quantities confirmed by the resolver.</summary>
    decimal TotalAllocated,
    /// <summary>Sum of all unmet quantities across all requests (always &gt;= 0).</summary>
    decimal TotalShortage,
    /// <summary>Number of requests processed, including fully and partially unmet ones.</summary>
    int TotalRequestsProcessed,
    /// <summary>Per-request resolution details ordered by processing priority (highest first).</summary>
    IReadOnlyList<ShortageResolverOutcome> Outcomes);

// ============================================================
//  ShortageResolver
// ============================================================

/// <summary>
/// Observer / Strategy pattern: Deterministic, in-memory shortage resolver that uses a
/// priority queue and a shared stock ledger to allocate limited inventory across competing
/// assistance requests. Supports multi-warehouse allocation and delegates candidate ranking
/// to <see cref="IAllocationStrategy"/>.
/// <para>
/// This class is intentionally database-free. It performs no stock reservations, does not
/// persist allocations, and does not publish domain events. Those operations belong to the
/// application service layer (Phase 3.3+).
/// </para>
/// </summary>
public class ShortageResolver
{
    // -----------------------------------------------------------------
    //  Constants
    // -----------------------------------------------------------------

    /// <summary>
    /// Maximum number of alternative warehouse suggestions to include per unmet request.
    /// </summary>
    private const int MaxAlternativeWarehouses = 3;

    // -----------------------------------------------------------------
    //  Dependencies
    // -----------------------------------------------------------------

    private readonly IAllocationStrategy _allocationStrategy;

    /// <summary>
    /// Initialises the ShortageResolver with the multi-constraint allocation strategy
    /// used for per-candidate scoring and ranked ordering.
    /// </summary>
    /// <param name="allocationStrategy">
    /// Strategy implementation (typically <c>MultiConstraintAllocationStrategy</c>)
    /// injected by the DI container.
    /// </param>
    public ShortageResolver(IAllocationStrategy allocationStrategy)
    {
        _allocationStrategy = allocationStrategy
            ?? throw new ArgumentNullException(nameof(allocationStrategy));
    }

    // -----------------------------------------------------------------
    //  Public API
    // -----------------------------------------------------------------

    /// <summary>
    /// Resolves a batch of competing requests for the same resource type using a priority
    /// queue and an in-memory stock ledger.
    /// <para>
    /// Processing order: highest <c>PriorityScore</c> first; ties broken by
    /// <c>ReferenceLabel</c> (lexicographic ascending) then <c>RequestId</c>
    /// (GUID string ascending) for full determinism.
    /// </para>
    /// <para>
    /// Each request is processed in full before the next is considered. Stock consumed
    /// by a higher-priority request is never re-offered to lower-priority requests.
    /// Alternative recommendations for unmet quantities only reference inventory remaining
    /// in the ledger after the current request's allocation — they never promise inventory
    /// already consumed by an earlier request in the same batch.
    /// </para>
    /// </summary>
    /// <param name="resourceTypeId">Resource type identifier being contested.</param>
    /// <param name="resourceTypeName">Display name used in result summaries.</param>
    /// <param name="requests">
    /// Competing requests to resolve. Duplicate <c>RequestId</c> entries are silently
    /// deduplicated (first occurrence retained). Each carries pre-fetched candidate depot stocks.
    /// </param>
    /// <returns>
    /// A <see cref="ShortageResolutionResult"/> with per-request outcomes, batch totals,
    /// and alternative recommendations for unmet portions.
    /// </returns>
    public ShortageResolutionResult Resolve(
        Guid resourceTypeId,
        string resourceTypeName,
        IReadOnlyList<ShortageResolverRequest> requests)
    {
        // --- Guard: empty / null input ------------------------------------
        if (requests is null || requests.Count == 0)
        {
            return BuildEmptyResult(resourceTypeId, resourceTypeName);
        }

        // --- Deduplicate requests by RequestId (first-seen wins) ----------
        var deduped = DeduplicateRequests(requests);

        // --- Build in-memory stock ledger (InventoryItemId → available qty)
        // Uses first-seen QuantityAvailable; deduplicates across all requests.
        var ledger = BuildStockLedger(deduped);

        // --- Snapshot total available stock before any allocation ----------
        decimal totalAvailable = ledger.Values.Sum();

        // --- Priority queue: MaxHeap by PriorityScore, deterministic tie-break
        var queue = BuildPriorityQueue(deduped);

        // --- Process requests in priority order ----------------------------
        decimal totalDemand    = 0m;
        decimal totalAllocated = 0m;
        var outcomes           = new List<ShortageResolverOutcome>(deduped.Count);

        while (queue.Count > 0)
        {
            var req = queue.Dequeue();

            if (req.RequestedQuantity <= 0m)
            {
                // Invalid quantity: unmet = Max(0, qty) prevents negative totals.
                outcomes.Add(BuildInvalidQuantityOutcome(req));
                // Do NOT add to totalDemand; skip entirely from totals.
                continue;
            }

            totalDemand += req.RequestedQuantity;

            var outcome = ProcessRequest(req, ledger);
            totalAllocated += outcome.AllocatedQuantity;
            outcomes.Add(outcome);
        }

        decimal totalShortage = Math.Max(0m, totalDemand - totalAllocated);

        return new ShortageResolutionResult(
            ResourceTypeId:         resourceTypeId,
            ResourceTypeName:       resourceTypeName,
            TotalAvailableStock:    totalAvailable,
            TotalDemandRequested:   totalDemand,
            TotalAllocated:         totalAllocated,
            TotalShortage:          totalShortage,
            TotalRequestsProcessed: outcomes.Count,
            Outcomes:               outcomes.AsReadOnly());
    }

    // -----------------------------------------------------------------
    //  Request deduplication
    // -----------------------------------------------------------------

    /// <summary>
    /// Removes duplicate <c>RequestId</c> entries, retaining the first occurrence
    /// to prevent the same request from consuming stock multiple times.
    /// </summary>
    private static List<ShortageResolverRequest> DeduplicateRequests(
        IReadOnlyList<ShortageResolverRequest> requests)
    {
        var seen   = new HashSet<Guid>();
        var result = new List<ShortageResolverRequest>(requests.Count);

        foreach (var req in requests)
        {
            if (seen.Add(req.RequestId))
                result.Add(req);
        }

        return result;
    }

    // -----------------------------------------------------------------
    //  Stock ledger construction
    // -----------------------------------------------------------------

    /// <summary>
    /// Builds an <c>InventoryItemId → available quantity</c> dictionary across all candidate
    /// depots in all requests. The first occurrence of each item sets its starting ledger
    /// balance; subsequent references to the same item ID are ignored, preventing
    /// double-registration across requests that share candidates.
    /// </summary>
    private static Dictionary<Guid, decimal> BuildStockLedger(
        IReadOnlyList<ShortageResolverRequest> requests)
    {
        var ledger = new Dictionary<Guid, decimal>();

        foreach (var req in requests)
        {
            foreach (var candidate in req.CandidateDepots)
            {
                if (!ledger.ContainsKey(candidate.InventoryItem.Id))
                {
                    // QuantityAvailable is a computed [NotMapped] property:
                    // QuantityTotal - QuantityReserved
                    ledger[candidate.InventoryItem.Id] =
                        Math.Max(0m, candidate.InventoryItem.QuantityAvailable);
                }
            }
        }

        return ledger;
    }

    // -----------------------------------------------------------------
    //  Priority queue construction
    // -----------------------------------------------------------------

    /// <summary>
    /// Builds a max-heap priority queue ordered by:
    /// <list type="number">
    ///   <item><c>PriorityScore</c> descending (highest processed first).</item>
    ///   <item><c>ReferenceLabel</c> ascending (lexicographic A before Z).</item>
    ///   <item><c>RequestId</c> GUID string ascending (ensures full determinism).</item>
    /// </list>
    /// .NET's <see cref="PriorityQueue{TElement,TPriority}"/> is a min-heap by default;
    /// the score is negated to achieve max-heap behaviour.
    /// </summary>
    private static PriorityQueue<ShortageResolverRequest, (decimal, string, string)> BuildPriorityQueue(
        IReadOnlyList<ShortageResolverRequest> requests)
    {
        var queue = new PriorityQueue<ShortageResolverRequest, (decimal Score, string Label, string Id)>(
            Comparer<(decimal Score, string Label, string Id)>.Create((a, b) =>
            {
                int sc = a.Score.CompareTo(b.Score);
                if (sc != 0) return sc;
                int lc = string.Compare(a.Label, b.Label, StringComparison.Ordinal);
                if (lc != 0) return lc;
                return string.Compare(a.Id, b.Id, StringComparison.Ordinal);
            }));

        foreach (var req in requests)
        {
            // Negate score so a higher PriorityScore → more negative → dequeued first by min-heap.
            queue.Enqueue(req, (-req.PriorityScore, req.ReferenceLabel, req.RequestId.ToString()));
        }

        return queue;
    }

    // -----------------------------------------------------------------
    //  Per-request multi-warehouse allocation
    // -----------------------------------------------------------------

    /// <summary>
    /// Processes one request against the shared stock ledger using multi-warehouse allocation.
    /// <para>
    /// Candidates are scored and ranked via <see cref="IAllocationStrategy"/> (or by
    /// ledger-balance / distance when no <c>AssistanceRequest</c> is provided).
    /// Duplicate <c>InventoryItemId</c> entries within this request's candidates are
    /// deduplicated before ranking to prevent double-consumption from the same item.
    /// Stock is consumed from candidates in ranked order until the request is fully
    /// satisfied or no further stock remains.
    /// </para>
    /// </summary>
    private ShortageResolverOutcome ProcessRequest(
        ShortageResolverRequest req,
        Dictionary<Guid, decimal> ledger)
    {
        // --- Deduplicate candidates by InventoryItemId (first-seen wins) ------
        var uniqueCandidates = DeduplicateCandidates(req.CandidateDepots);

        // --- Build ledger-adjusted candidates and rank them -------------------
        var rankedItems = GetRankedItems(req, uniqueCandidates, ledger);

        // --- Multi-warehouse allocation: consume in ranked order --------------
        decimal remaining  = req.RequestedQuantity;
        var    segments    = new List<SourceAllocationSegment>();

        foreach (var item in rankedItems)
        {
            if (remaining <= 0m) break;

            decimal inLedger = ledger.TryGetValue(item.InventoryItemId, out decimal bal) ? bal : 0m;
            if (inLedger <= 0m) continue;

            decimal canTake = Math.Min(inLedger, remaining);
            ledger[item.InventoryItemId] -= canTake;   // commit consumption to shared ledger
            remaining -= canTake;

            segments.Add(new SourceAllocationSegment(
                InventoryItemId:  item.InventoryItemId,
                WarehouseId:      item.WarehouseId,
                WarehouseName:    item.WarehouseName,
                QuantityConsumed: canTake));
        }

        decimal totalAllocated = segments.Sum(s => s.QuantityConsumed);
        decimal unmet          = Math.Max(0m, req.RequestedQuantity - totalAllocated);
        bool    isPartial      = totalAllocated > 0m && unmet > 0m;
        bool    isFullShortage = totalAllocated == 0m;

        var primarySegment  = segments.Count > 0 ? segments[0] : null;

        // --- Build alternatives using post-allocation ledger state ------------
        // The consumed segments are excluded from alternatives, so alternatives
        // only reference inventory genuinely remaining in the ledger.
        var consumedItemIds = new HashSet<Guid>(segments.Select(s => s.InventoryItemId));
        var alternatives    = unmet > 0m
            ? BuildAlternatives(req, uniqueCandidates, ledger, consumedItemIds, unmet)
            : (IReadOnlyList<ShortageAlternativeDto>)Array.Empty<ShortageAlternativeDto>();

        string explanation = BuildExplanation(req, totalAllocated, unmet,
            isPartial, isFullShortage, segments, alternatives);

        return new ShortageResolverOutcome(
            RequestId:              req.RequestId,
            ReferenceLabel:         req.ReferenceLabel,
            AllocatedQuantity:      totalAllocated,
            UnmetQuantity:          unmet,
            IsPartial:              isPartial,
            IsFullShortage:         isFullShortage,
            AllocationSegments:     segments.AsReadOnly(),
            PrimaryInventoryItemId: primarySegment?.InventoryItemId,
            PrimaryWarehouseId:     primarySegment?.WarehouseId,
            ProposedAlternatives:   alternatives,
            Explanation:            explanation);
    }

    // -----------------------------------------------------------------
    //  Candidate deduplication (within a single request)
    // -----------------------------------------------------------------

    /// <summary>
    /// Removes duplicate <c>InventoryItemId</c> entries within a request's candidate list,
    /// keeping the first occurrence (which typically has the most accurate entity state).
    /// </summary>
    private static List<WarehouseCandidateStock> DeduplicateCandidates(
        IReadOnlyList<WarehouseCandidateStock> candidates)
    {
        var seen   = new HashSet<Guid>();
        var result = new List<WarehouseCandidateStock>(candidates.Count);

        foreach (var c in candidates)
        {
            if (seen.Add(c.InventoryItem.Id))
                result.Add(c);
        }

        return result;
    }

    // -----------------------------------------------------------------
    //  Candidate ranking using IAllocationStrategy
    // -----------------------------------------------------------------

    /// <summary>
    /// Returns candidates in scored order using <see cref="IAllocationStrategy"/> when
    /// a full <see cref="AssistanceRequest"/> is available, or falls back to a
    /// ledger-balance / distance sort when it is not.
    /// <para>
    /// Candidates are presented to the strategy with their <c>InventoryItem</c> quantities
    /// adjusted to the current ledger balance so the scoring reflects genuinely remaining
    /// stock, not the original entity state.
    /// </para>
    /// </summary>
    private IReadOnlyList<AllocationCandidateEvaluation> GetRankedItems(
        ShortageResolverRequest req,
        List<WarehouseCandidateStock> uniqueCandidates,
        Dictionary<Guid, decimal> ledger)
    {
        // Filter to candidates with any ledger balance remaining
        var withStock = uniqueCandidates
            .Where(c => ledger.TryGetValue(c.InventoryItem.Id, out decimal b) && b > 0m)
            .ToList();

        if (withStock.Count == 0)
            return Array.Empty<AllocationCandidateEvaluation>();

        // --- Path A: strategy-based ranking (requires AssistanceRequest) ------
        if (req.AssistanceRequest is not null)
        {
            // Create ledger-adjusted copies of InventoryItem so the strategy sees
            // current remaining balances, not the original entity quantities.
            var adjustedCandidates = withStock
                .Select(c =>
                {
                    decimal balance = ledger[c.InventoryItem.Id];
                    // Build a minimal adjusted InventoryItem reflecting ledger state.
                    var adjusted = new InventoryItem
                    {
                        Id               = c.InventoryItem.Id,
                        ResourceTypeId   = c.InventoryItem.ResourceTypeId,
                        WarehouseId      = c.InventoryItem.WarehouseId,
                        CrisisEventId    = c.InventoryItem.CrisisEventId,
                        District         = c.InventoryItem.District,
                        Province         = c.InventoryItem.Province,
                        // Represent ledger balance as QuantityTotal with zero reserved
                        // so QuantityAvailable == balance.
                        QuantityTotal    = balance,
                        QuantityReserved = 0m,
                        ReorderLevel     = c.InventoryItem.ReorderLevel,
                        LastRestockedUtc = c.InventoryItem.LastRestockedUtc,
                        RowVersion       = c.InventoryItem.RowVersion,
                    };
                    return c with { InventoryItem = adjusted };
                })
                .ToList();

            var context = new AllocationRequestEvaluationContext(
                Request:         req.AssistanceRequest,
                HouseholdProfile: req.HouseholdProfile,
                RequestedQuantity: req.RequestedQuantity,
                CandidateDepots:  adjustedCandidates.AsReadOnly(),
                Weights:          req.ScoringWeights ?? new AllocationScoringWeights());

            var strategyResult = _allocationStrategy.EvaluateAllocations(context);
            return strategyResult.RankedCandidates;
        }

        // --- Path B: fallback ranking when AssistanceRequest is not available --
        // Order by ledger balance descending, then distance ascending, then ItemId.
        return withStock
            .Select(c =>
            {
                decimal balance = ledger[c.InventoryItem.Id];
                return new AllocationCandidateEvaluation(
                    InventoryItemId:       c.InventoryItem.Id,
                    ResourceName:          c.ResourceType.Name,
                    WarehouseId:           c.Warehouse.Id,
                    WarehouseName:         c.Warehouse.Name,
                    AvailableQuantity:     balance,
                    AllocatableQuantity:   Math.Min(balance, req.RequestedQuantity),
                    DistanceKm:            c.DistanceKm,
                    EstimatedDeliveryMins: c.EstimatedDeliveryMinutes,
                    TotalScore:            0m,   // no scoring without AssistanceRequest
                    Constraints:           new ConstraintBreakdownDto(
                        Distance: new ConstraintValueDto(c.DistanceKm, true, $"{c.DistanceKm:0.#} km")),
                    Rationale: "Fallback order: ledger balance descending, distance ascending.");
            })
            .OrderByDescending(e => e.AvailableQuantity)
            .ThenBy(e => e.DistanceKm)
            .ThenBy(e => e.InventoryItemId)
            .ToList();
    }

    // -----------------------------------------------------------------
    //  Alternative recommendation logic
    // -----------------------------------------------------------------

    /// <summary>
    /// Builds alternative fulfillment suggestions for the unmet portion of a request,
    /// using only inventory that remains in the ledger AFTER multi-warehouse allocation
    /// for this request has completed.
    /// <para>
    /// Three alternative types are considered:
    /// <list type="number">
    ///   <item><b>OtherWarehouse</b>: Depots with positive ledger balance that were
    ///     not consumed as a primary source for this request.</item>
    ///   <item><b>SubstituteResource</b>: Not generated — <see cref="ResourceType"/>
    ///     has no substitution or compatibility field in the current domain model.
    ///     Noted as a known gap, not invented.</item>
    ///   <item><b>PartnerRequest</b>: Recommended for genuinely unresolvable shortages —
    ///     i.e., when warehouse alternatives cannot fully cover the remaining unmet quantity.</item>
    /// </list>
    /// </para>
    /// </summary>
    private static IReadOnlyList<ShortageAlternativeDto> BuildAlternatives(
        ShortageResolverRequest req,
        List<WarehouseCandidateStock> uniqueCandidates,
        Dictionary<Guid, decimal> ledger,
        HashSet<Guid> consumedItemIds,
        decimal unmetQuantity)
    {
        var alternatives = new List<ShortageAlternativeDto>();

        // ---- Alternative type 1: other warehouses with remaining ledger stock ----
        // Exclude candidates already used as primary sources for this request.
        // Show only inventory that is genuinely still available in the shared ledger.
        var alternativeDepots = uniqueCandidates
            .Where(c => !consumedItemIds.Contains(c.InventoryItem.Id)
                     && ledger.TryGetValue(c.InventoryItem.Id, out decimal bal) && bal > 0m)
            .OrderByDescending(c => ledger[c.InventoryItem.Id])
            .ThenBy(c => c.DistanceKm)
            .Take(MaxAlternativeWarehouses)
            .ToList();

        decimal coveredByAlts = 0m;

        foreach (var depot in alternativeDepots)
        {
            decimal altBalance = ledger[depot.InventoryItem.Id];
            decimal canCover   = Math.Min(altBalance, unmetQuantity - coveredByAlts);
            coveredByAlts += canCover;

            alternatives.Add(new ShortageAlternativeDto(
                AlternativeType:            "OtherWarehouse",
                Description:               $"{depot.Warehouse.Name} has {altBalance:0.##} units " +
                                            $"remaining in ledger ({depot.DistanceKm:0.#} km from request). " +
                                            $"Can contribute up to {canCover:0.##} units toward the {unmetQuantity:0.##}-unit shortage.",
                AlternativeInventoryItemId: depot.InventoryItem.Id,
                AlternativeWarehouseId:     depot.Warehouse.Id,
                PartnerOrganisationId:      null,
                AvailableQuantity:          altBalance,
                Tradeoffs:                 BuildWarehouseAlternativeTradeoffs(depot, altBalance, unmetQuantity)));
        }

        // ---- Alternative type 2: substitute resources -------------------------
        // Not generated: ResourceType has no substitution compatibility relationship
        // in the current domain. If SubstituteResourceTypeId is added in a future
        // domain change, this is where the logic would go.

        // ---- Alternative type 3: partner request recommendation ---------------
        // Only raised for the quantity genuinely unresolvable from internal alternatives.
        decimal stillUnmet = Math.Max(0m, unmetQuantity - coveredByAlts);

        if (stillUnmet > 0m)
        {
            alternatives.Add(new ShortageAlternativeDto(
                AlternativeType:            "PartnerRequest",
                Description:               $"Raise an inter-agency partner resource request for " +
                                            $"{stillUnmet:0.##} units of this resource type. " +
                                            $"Internal warehouse stock cannot cover this portion of the shortage.",
                AlternativeInventoryItemId: null,
                AlternativeWarehouseId:     null,
                PartnerOrganisationId:      null,   // Specific partner chosen by coordinator at approval stage
                AvailableQuantity:          0m,
                Tradeoffs:                 new string[]
                {
                    "Dependent on partner organization acceptance and delivery lead time.",
                    "May require additional coordination overhead.",
                    "Actual availability from partner cannot be guaranteed at this stage."
                }));
        }

        return alternatives.AsReadOnly();
    }

    /// <summary>
    /// Generates trade-off notes for a warehouse alternative suggestion.
    /// </summary>
    private static IReadOnlyList<string> BuildWarehouseAlternativeTradeoffs(
        WarehouseCandidateStock depot,
        decimal altBalance,
        decimal unmetQuantity)
    {
        var tradeoffs = new List<string>();

        if (depot.DistanceKm > 30m)
            tradeoffs.Add($"Long transit: {depot.DistanceKm:0.#} km may increase delivery time significantly.");

        if (altBalance < unmetQuantity)
            tradeoffs.Add($"Partial cover only: {altBalance:0.##} available vs {unmetQuantity:0.##} still needed.");

        if (depot.ActiveAllocationsCount >= 15)
            tradeoffs.Add($"Depot is heavily loaded ({depot.ActiveAllocationsCount} active allocations).");

        if (depot.ResourceType.IsPerishable && depot.InventoryItem.LastRestockedUtc.HasValue)
        {
            double ageDays = (DateTime.UtcNow - depot.InventoryItem.LastRestockedUtc.Value).TotalDays;
            if (ageDays > 20)
                tradeoffs.Add($"Perishable stock is {ageDays:0} days old — verify condition before dispatch.");
        }

        if (tradeoffs.Count == 0)
            tradeoffs.Add("No significant trade-offs identified for this alternative.");

        return tradeoffs.AsReadOnly();
    }

    // -----------------------------------------------------------------
    //  Explanation generation
    // -----------------------------------------------------------------

    /// <summary>
    /// Builds a plain-language explanation of a resolution decision including all
    /// warehouse segments used in multi-source allocation.
    /// </summary>
    private static string BuildExplanation(
        ShortageResolverRequest req,
        decimal allocated,
        decimal unmet,
        bool isPartial,
        bool isFullShortage,
        IReadOnlyList<SourceAllocationSegment> segments,
        IReadOnlyList<ShortageAlternativeDto> alternatives)
    {
        var sb = new StringBuilder();
        sb.Append($"Request {req.ReferenceLabel} (priority score {req.PriorityScore:0.##}, " +
                  $"quantity needed {req.RequestedQuantity:0.##}): ");

        if (isFullShortage)
        {
            sb.Append("No stock was available from any candidate depot — full shortage declared.");
        }
        else if (isPartial)
        {
            if (segments.Count == 1)
            {
                sb.Append($"Partial allocation: {allocated:0.##} units allocated from " +
                          $"{segments[0].WarehouseName}; {unmet:0.##} units remain unmet.");
            }
            else
            {
                var segDesc = string.Join(", ", segments.Select(s =>
                    $"{s.QuantityConsumed:0.##} from {s.WarehouseName}"));
                sb.Append($"Partial multi-warehouse allocation: {allocated:0.##} units total " +
                          $"({segDesc}); {unmet:0.##} units remain unmet.");
            }
        }
        else
        {
            if (segments.Count == 1)
            {
                sb.Append($"Full allocation: {allocated:0.##} units allocated from " +
                          $"{segments[0].WarehouseName}. Request fully satisfied.");
            }
            else
            {
                var segDesc = string.Join(", ", segments.Select(s =>
                    $"{s.QuantityConsumed:0.##} from {s.WarehouseName}"));
                sb.Append($"Full multi-warehouse allocation: {allocated:0.##} units total " +
                          $"({segDesc}). Request fully satisfied.");
            }
        }

        if (alternatives.Count > 0)
        {
            int warehouseAlts = alternatives.Count(a => a.AlternativeType == "OtherWarehouse");
            bool hasPartner   = alternatives.Any(a => a.AlternativeType == "PartnerRequest");

            sb.Append(" ");
            if (warehouseAlts > 0)
                sb.Append($"{warehouseAlts} alternative depot(s) proposed for unmet quantity.");
            if (hasPartner)
                sb.Append(" Partner procurement request recommended for genuinely unresolvable shortage.");
        }

        return sb.ToString().TrimEnd();
    }

    // -----------------------------------------------------------------
    //  Edge case helpers
    // -----------------------------------------------------------------

    /// <summary>
    /// Returns a zero-allocation outcome for a request with an invalid or non-positive quantity.
    /// The unmet quantity is clamped to <c>Max(0, RequestedQuantity)</c> to prevent negative totals.
    /// Such requests are excluded from <c>TotalDemandRequested</c> in the batch result.
    /// </summary>
    private static ShortageResolverOutcome BuildInvalidQuantityOutcome(ShortageResolverRequest req)
    {
        return new ShortageResolverOutcome(
            RequestId:              req.RequestId,
            ReferenceLabel:         req.ReferenceLabel,
            AllocatedQuantity:      0m,
            UnmetQuantity:          0m,     // clamped — not added to totals
            IsPartial:              false,
            IsFullShortage:         true,
            AllocationSegments:     Array.Empty<SourceAllocationSegment>(),
            PrimaryInventoryItemId: null,
            PrimaryWarehouseId:     null,
            ProposedAlternatives:   Array.Empty<ShortageAlternativeDto>(),
            Explanation:            $"Request {req.ReferenceLabel} has an invalid or zero " +
                                    $"requested quantity ({req.RequestedQuantity:0.##}) and was excluded from batch totals.");
    }

    /// <summary>Constructs a zero-total result for an empty or null request list.</summary>
    private static ShortageResolutionResult BuildEmptyResult(Guid resourceTypeId, string resourceTypeName)
    {
        return new ShortageResolutionResult(
            ResourceTypeId:         resourceTypeId,
            ResourceTypeName:       resourceTypeName,
            TotalAvailableStock:    0m,
            TotalDemandRequested:   0m,
            TotalAllocated:         0m,
            TotalShortage:          0m,
            TotalRequestsProcessed: 0,
            Outcomes:               Array.Empty<ShortageResolverOutcome>());
    }

    // -----------------------------------------------------------------
    //  DTO mapping helper (Application layer bridge)
    // -----------------------------------------------------------------

    /// <summary>
    /// Maps a <see cref="ShortageResolutionResult"/> to the existing
    /// <see cref="BatchShortageResolveResultDto"/> contract used by the API controller.
    /// <para>
    /// <c>AllocationId</c> and <c>AlternativeOfAllocationId</c> are intentionally null —
    /// they are assigned by the application service (Phase 3.3) when it persists individual
    /// <c>ResourceAllocation</c> records for each <see cref="SourceAllocationSegment"/>.
    /// </para>
    /// </summary>
    /// <param name="result">Resolver output from <see cref="Resolve"/>.</param>
    /// <returns>API-ready DTO matching <c>POST /api/logistics/shortages/resolve</c>.</returns>
    public static BatchShortageResolveResultDto MapToDto(ShortageResolutionResult result)
    {
        var allocationDtos = result.Outcomes
            .Select(o => new ResolvedRequestAllocationDto(
                RequestId:                o.RequestId,
                AllocatedQuantity:        o.AllocatedQuantity,
                UnmetQuantity:            o.UnmetQuantity,
                IsPartial:                o.IsPartial,
                InventoryItemId:          o.PrimaryInventoryItemId,  // primary segment only
                AllocationId:             null,                       // assigned on persist
                AlternativeOfAllocationId: null,                      // assigned on persist
                ProposedAlternatives:     o.ProposedAlternatives))
            .ToList()
            .AsReadOnly();

        return new BatchShortageResolveResultDto(
            ResourceTypeId:         result.ResourceTypeId,
            ResourceTypeName:       result.ResourceTypeName,
            TotalAvailableStock:    result.TotalAvailableStock,
            TotalDemandRequested:   result.TotalDemandRequested,
            TotalAllocated:         result.TotalAllocated,
            TotalShortage:          result.TotalShortage,
            TotalRequestsProcessed: result.TotalRequestsProcessed,
            Allocations:            allocationDtos);
    }
}
