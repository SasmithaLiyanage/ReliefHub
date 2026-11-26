using System.Text.Json;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Logistics;

/// <summary>
/// Repository pattern: Application service producing operational logistics summaries
/// (<c>GET /api/logistics/summary</c>).
/// <para>
/// Design guarantees:
/// <list type="bullet">
///   <item>All aggregations execute via unpaginated repository queries (no <c>MaxPageSize = 500</c> truncation).</item>
///   <item>Never combines incompatible resource units into misleading scalar sums: when multiple distinct units
///     coexist, summary quantity fields remain <c>0</c> and <c>HasMixedUnits</c> is <c>true</c>, while
///     <c>UnitBreakdowns</c> provides exact totals per homogeneous unit.</item>
///   <item>Never invents warehouse capacity values or synthetic shortages: utilisation reflects
///     reserved-to-total stock ratio, and shortage alerts derive strictly from genuine pending
///     <c>ResourceMatch</c> proposals reporting <c>HasShortage == true</c>.</item>
/// </list>
/// </para>
/// </summary>
public class LogisticsSummaryService : ILogisticsSummaryService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IWarehouseRepository          _warehouseRepo;
    private readonly IResourceTypeRepository       _resourceTypeRepo;
    private readonly IInventoryRepository          _inventoryRepo;
    private readonly IResourceAllocationRepository _allocationRepo;
    private readonly IDispatchRecordRepository     _dispatchRepo;
    private readonly IAssistanceRequestRepository  _requestRepo;
    private readonly ILogisticsContextRepository   _contextRepo;

    /// <summary>Initialises <see cref="LogisticsSummaryService"/> with all required dependencies.</summary>
    public LogisticsSummaryService(
        IWarehouseRepository          warehouseRepo,
        IResourceTypeRepository       resourceTypeRepo,
        IInventoryRepository          inventoryRepo,
        IResourceAllocationRepository allocationRepo,
        IDispatchRecordRepository     dispatchRepo,
        IAssistanceRequestRepository  requestRepo,
        ILogisticsContextRepository   contextRepo)
    {
        _warehouseRepo    = warehouseRepo;
        _resourceTypeRepo = resourceTypeRepo;
        _inventoryRepo    = inventoryRepo;
        _allocationRepo   = allocationRepo;
        _dispatchRepo     = dispatchRepo;
        _requestRepo      = requestRepo;
        _contextRepo      = contextRepo;
    }

    /// <summary>
    /// Computes unpaginated, unit-safe warehouse, category, inventory, allocation,
    /// dispatch, and shortage statistics optionally scoped to <paramref name="crisisEventId"/>.
    /// </summary>
    public async Task<LogisticsSummaryDto> GetSummaryAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        int totalWarehouses    = await _warehouseRepo.CountAsync(crisisEventId, isActive: true, ct);
        var activeWarehouses   = await _warehouseRepo.GetActiveDepotsAsync(crisisEventId, ct);
        var (_, totalTypes)    = await _resourceTypeRepo.ListAsync(null, null, null, 1, 1, null, false, ct);
        var breakdownRows      = await _inventoryRepo.GetUnitAwareSummaryBreakdownAsync(crisisEventId, ct);
        var allocCounts        = await _allocationRepo.GetStatusCountsAsync(crisisEventId, ct);
        var dispatchCounts     = await _dispatchRepo.GetStatusCountsAsync(crisisEventId, ct);
        var shortageCandidates = await _contextRepo.GetActiveResourceMatchRecommendationsAsync(ct);

        int totalInventoryItems = breakdownRows.Sum(r => r.ItemCount);
        int lowStockCount       = breakdownRows.Sum(r => r.LowStockCount);

        int pendingDispatchesCount =
            dispatchCounts.GetValueOrDefault(DispatchStatus.Scheduled) +
            dispatchCounts.GetValueOrDefault(DispatchStatus.InTransit);

        // --- Overall unit-safe aggregation ---
        var overallUnitBreakdowns = BuildUnitBreakdowns(
            breakdownRows.Select(r => (NormalizeUnit(r.Unit), (string?)null, r.ItemCount, r.TotalQuantity, r.ReservedQuantity, r.LowStockCount)));

        var (overallTotal, overallReserved, overallAvailable, overallUtil, overallHasMixed) =
            ResolveScalarAggregate(overallUnitBreakdowns);

        // --- Per-depot summaries (unpaginated, unit-safe) ---
        var rowsByWarehouse = breakdownRows
            .GroupBy(r => r.WarehouseId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var depotSummaries = activeWarehouses
            .Where(w => w.IsActive)
            .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .Select(w =>
            {
                rowsByWarehouse.TryGetValue(w.Id, out var wRows);
                wRows ??= new();

                var unitBreakdowns = BuildUnitBreakdowns(
                    wRows.Select(r => (NormalizeUnit(r.Unit), (string?)null, r.ItemCount, r.TotalQuantity, r.ReservedQuantity, r.LowStockCount)));

                var (tot, res, avail, util, hasMixed) = ResolveScalarAggregate(unitBreakdowns);
                string? primaryUnit = !hasMixed && unitBreakdowns.Count == 1 ? unitBreakdowns[0].Unit : null;

                return new DepotStockSummaryDto(
                    DepotId:               w.Id,
                    DepotName:             w.Name,
                    District:              w.District,
                    ItemCount:             wRows.Sum(r => r.ItemCount),
                    TotalQuantity:         tot,
                    ReservedQuantity:      res,
                    AvailableQuantity:     avail,
                    UtilisationPercentage: util,
                    LowStockItemsCount:    wRows.Sum(r => r.LowStockCount),
                    PrimaryUnit:           primaryUnit,
                    HasMixedUnits:         hasMixed,
                    UnitBreakdowns:        unitBreakdowns);
            })
            .ToList()
            .AsReadOnly();

        // --- Per-category summaries (unpaginated, unit-safe) ---
        var categorySummaries = breakdownRows
            .GroupBy(r => r.Category)
            .OrderBy(g => g.Key.ToString(), StringComparer.Ordinal)
            .Select(g =>
            {
                var unitBreakdowns = BuildUnitBreakdowns(
                    g.Select(r => (NormalizeUnit(r.Unit), (string?)g.Key.ToString(), r.ItemCount, r.TotalQuantity, r.ReservedQuantity, r.LowStockCount)));

                var (tot, res, avail, util, hasMixed) = ResolveScalarAggregate(unitBreakdowns);
                string? primaryUnit = !hasMixed && unitBreakdowns.Count == 1 ? unitBreakdowns[0].Unit : null;

                return new CategoryStockSummaryDto(
                    Category:              g.Key.ToString().ToLowerInvariant(),
                    ItemCount:             g.Sum(r => r.ItemCount),
                    TotalQuantity:         tot,
                    ReservedQuantity:      res,
                    AvailableQuantity:     avail,
                    UtilisationPercentage: util,
                    LowStockCount:         g.Sum(r => r.LowStockCount),
                    PrimaryUnit:           primaryUnit,
                    HasMixedUnits:         hasMixed,
                    UnitBreakdowns:        unitBreakdowns);
            })
            .ToList()
            .AsReadOnly();

        // --- Genuine unresolved shortage alerts (never invented from low-stock alone) ---
        var shortageAlerts = await BuildGenuineShortageAlertsAsync(shortageCandidates, crisisEventId, ct);

        var allocStatusMap = allocCounts.ToDictionary(
            kv => kv.Key.ToString().ToLowerInvariant(),
            kv => kv.Value);

        var dispatchStatusMap = dispatchCounts.ToDictionary(
            kv => kv.Key.ToString().ToLowerInvariant(),
            kv => kv.Value);

        return new LogisticsSummaryDto(
            TotalWarehouses:              totalWarehouses,
            TotalResourceTypes:           totalTypes,
            TotalInventoryItems:          totalInventoryItems,
            TotalStockQuantity:           overallTotal,
            TotalReservedQuantity:        overallReserved,
            TotalAvailableQuantity:       overallAvailable,
            OverallUtilisationPercentage: overallUtil,
            LowStockCount:                lowStockCount,
            ActiveShortagesCount:         shortageAlerts.Count,
            PendingDispatchesCount:       pendingDispatchesCount,
            Depots:                       depotSummaries,
            Categories:                   categorySummaries,
            RecentShortageAlerts:         shortageAlerts,
            UnitBreakdowns:               overallUnitBreakdowns,
            HasMixedUnits:                overallHasMixed,
            AllocationCountsByStatus:     allocStatusMap,
            DispatchCountsByStatus:       dispatchStatusMap);
    }

    // ================================================================
    //  Unit-Safe Aggregation & Shortage Alert Helpers
    // ================================================================

    private static IReadOnlyList<UnitStockSummaryDto> BuildUnitBreakdowns(
        IEnumerable<(string Unit, string? Category, int ItemCount, decimal TotalQuantity, decimal ReservedQuantity, int LowStockCount)> rows)
    {
        return rows
            .GroupBy(r => r.Unit, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                decimal tot   = g.Sum(x => x.TotalQuantity);
                decimal res   = g.Sum(x => x.ReservedQuantity);
                decimal avail = Math.Max(0m, tot - res);
                decimal util  = tot > 0m ? Math.Round(res / tot * 100m, 2) : 0m;

                return new UnitStockSummaryDto(
                    Unit:                  g.First().Unit,
                    Category:              g.First().Category,
                    ItemCount:             g.Sum(x => x.ItemCount),
                    TotalQuantity:         tot,
                    ReservedQuantity:      res,
                    AvailableQuantity:     avail,
                    UtilisationPercentage: util,
                    LowStockCount:         g.Sum(x => x.LowStockCount));
            })
            .ToList()
            .AsReadOnly();
    }

    private static (decimal Total, decimal Reserved, decimal Available, decimal Utilisation, bool HasMixedUnits) ResolveScalarAggregate(
        IReadOnlyList<UnitStockSummaryDto> unitBreakdowns)
    {
        if (unitBreakdowns.Count == 0)
            return (0m, 0m, 0m, 0m, false);

        if (unitBreakdowns.Count == 1)
        {
            var single = unitBreakdowns[0];
            return (
                single.TotalQuantity,
                single.ReservedQuantity,
                single.AvailableQuantity,
                single.UtilisationPercentage,
                false);
        }

        // Mixed units detected: never sum incompatible units into misleading scalar quantities
        return (0m, 0m, 0m, 0m, true);
    }

    private async Task<IReadOnlyList<ShortageAlertSummaryDto>> BuildGenuineShortageAlertsAsync(
        IReadOnlyList<AiRecommendation> resourceMatchRecommendations,
        Guid? crisisEventId,
        CancellationToken ct)
    {
        var grouped           = new Dictionary<(Guid ResourceTypeId, string Unit), (HashSet<Guid> RequestIds, decimal Deficit, DateTime LatestUtc)>();
        var requestCache      = new Dictionary<Guid, AssistanceRequest?>();
        var allocationsCache  = new Dictionary<Guid, List<ResourceAllocation>>();
        var itemTypeCache     = new Dictionary<Guid, Guid>();
        var latestByReqAndRt  = new Dictionary<(Guid RequestId, Guid ResourceTypeId), (AiRecommendation Rec, StoredAllocationProposalSnapshot Snap)>();

        foreach (var rec in resourceMatchRecommendations)
        {
            if (string.IsNullOrWhiteSpace(rec.OutputJson))
                continue;

            StoredAllocationProposalSnapshot? snap;
            try
            {
                snap = JsonSerializer.Deserialize<StoredAllocationProposalSnapshot>(rec.OutputJson, JsonOptions);
            }
            catch
            {
                continue;
            }

            if (snap is null || snap.ResourceTypeId == Guid.Empty || snap.RequestedQuantity <= 0m)
                continue;

            var reqKey = (snap.RequestId, snap.ResourceTypeId);
            if (!latestByReqAndRt.TryGetValue(reqKey, out var existingEntry) ||
                rec.CreatedAtUtc > existingEntry.Rec.CreatedAtUtc)
            {
                latestByReqAndRt[reqKey] = (rec, snap);
            }
        }

        foreach (var (_, (rec, snap)) in latestByReqAndRt)
        {
            if (!requestCache.TryGetValue(snap.RequestId, out var req))
            {
                req = await _requestRepo.GetByIdAsync(snap.RequestId, ct);
                requestCache[snap.RequestId] = req;
            }

            if (req is null ||
                req.Status is RequestStatus.Closed or RequestStatus.Rejected or RequestStatus.Merged or RequestStatus.Delivered)
            {
                continue;
            }

            if (crisisEventId.HasValue && req.CrisisEventId != crisisEventId.Value)
                continue;

            if (!allocationsCache.TryGetValue(snap.RequestId, out var reqAllocations))
            {
                reqAllocations = await _allocationRepo.GetByRequestIdAsync(snap.RequestId, ct);
                allocationsCache[snap.RequestId] = reqAllocations;
            }

            decimal actualAllocatedForType = 0m;
            foreach (var alloc in reqAllocations)
            {
                if (alloc.Status is not (AllocationStatus.Allocated or AllocationStatus.Dispatched or AllocationStatus.Delivered))
                    continue;

                if (!itemTypeCache.TryGetValue(alloc.InventoryItemId, out Guid itemRtId))
                {
                    var item = await _inventoryRepo.GetByIdAsync(alloc.InventoryItemId, ct);
                    itemRtId = item?.ResourceTypeId ?? Guid.Empty;
                    itemTypeCache[alloc.InventoryItemId] = itemRtId;
                }

                if (itemRtId == snap.ResourceTypeId)
                    actualAllocatedForType += alloc.Quantity;
            }

            decimal projectedFulfilled = rec.Status == RecommendationStatus.Pending
                ? Math.Max(actualAllocatedForType, snap.RankedMatches?.Sum(m => m.AllocatedQuantity) ?? 0m)
                : actualAllocatedForType;

            decimal deficit = Math.Max(0m, snap.RequestedQuantity - projectedFulfilled);
            if (deficit <= 0m)
                continue;

            if (rec.Status == RecommendationStatus.Pending && !snap.HasShortage)
                continue;

            var key = (snap.ResourceTypeId, NormalizeUnit(snap.Unit));
            if (!grouped.TryGetValue(key, out var entry))
            {
                entry = (new HashSet<Guid>(), 0m, rec.CreatedAtUtc);
            }

            if (entry.RequestIds.Add(snap.RequestId))
            {
                entry.Deficit += deficit;
            }

            if (rec.CreatedAtUtc > entry.LatestUtc)
                entry.LatestUtc = rec.CreatedAtUtc;

            grouped[key] = entry;
        }

        if (grouped.Count == 0)
            return Array.Empty<ShortageAlertSummaryDto>();

        var alerts = new List<ShortageAlertSummaryDto>(grouped.Count);
        foreach (var ((resourceTypeId, unit), data) in grouped)
        {
            var rt = await _resourceTypeRepo.GetByIdAsync(resourceTypeId, ct);
            if (rt is null)
                continue;

            string severity = data.RequestIds.Count >= 3 || data.Deficit >= 100m
                ? "critical"
                : "high";

            alerts.Add(new ShortageAlertSummaryDto(
                ResourceTypeId:        rt.Id,
                ResourceName:          rt.Name,
                Category:              rt.Category.ToString().ToLowerInvariant(),
                DeficitQuantity:       data.Deficit,
                Unit:                  rt.Unit,
                AffectedRequestsCount: data.RequestIds.Count,
                SeverityLevel:         severity,
                DetectedAtUtc:         data.LatestUtc));
        }

        return alerts
            .OrderByDescending(a => a.DetectedAtUtc)
            .ThenByDescending(a => a.DeficitQuantity)
            .ToList()
            .AsReadOnly();
    }

    private static string NormalizeUnit(string? unit) =>
        string.IsNullOrWhiteSpace(unit) ? "unspecified" : unit.Trim();
}
