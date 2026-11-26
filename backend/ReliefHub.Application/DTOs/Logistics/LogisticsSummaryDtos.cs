namespace ReliefHub.Application.DTOs.Logistics;

/// <summary>
/// Homogeneous unit-scoped stock aggregation so incompatible resource units
/// (e.g., kg, liters, kits, tents) are never combined into a single summed quantity.
/// </summary>
public record UnitStockSummaryDto(
    string Unit,
    string? Category,
    int ItemCount,
    decimal TotalQuantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    decimal UtilisationPercentage,
    int LowStockCount);

/// <summary>
/// Operational logistics summary covering warehouse totals, shortages, unit-safe stock
/// breakdowns, and allocation/dispatch statistics.
/// Note: <see cref="OverallUtilisationPercentage"/> represents reserved-to-total stock ratio
/// (stock reservation utilisation), not physical warehouse storage capacity.
/// </summary>
public record LogisticsSummaryDto(
    int TotalWarehouses,
    int TotalResourceTypes,
    int TotalInventoryItems,
    decimal TotalStockQuantity,
    decimal TotalReservedQuantity,
    decimal TotalAvailableQuantity,
    decimal OverallUtilisationPercentage,
    int LowStockCount,
    int ActiveShortagesCount,
    int PendingDispatchesCount,
    IReadOnlyList<DepotStockSummaryDto> Depots,
    IReadOnlyList<CategoryStockSummaryDto> Categories,
    IReadOnlyList<ShortageAlertSummaryDto> RecentShortageAlerts,
    IReadOnlyList<UnitStockSummaryDto>? UnitBreakdowns = null,
    bool HasMixedUnits = false,
    IReadOnlyDictionary<string, int>? AllocationCountsByStatus = null,
    IReadOnlyDictionary<string, int>? DispatchCountsByStatus = null);

/// <summary>
/// Aggregated stock metrics for a specific depot/warehouse.
/// Note: <see cref="UtilisationPercentage"/> reflects reserved-to-total stock ratio
/// (since <c>Warehouse</c> has no physical maximum capacity column in the domain).
/// When <see cref="HasMixedUnits"/> is true, quantity fields remain 0 and
/// <see cref="UnitBreakdowns"/> reports accurate totals per unit.
/// </summary>
public record DepotStockSummaryDto(
    Guid DepotId,
    string DepotName,
    string? District,
    int ItemCount,
    decimal TotalQuantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    decimal UtilisationPercentage,
    int LowStockItemsCount,
    string? PrimaryUnit = null,
    bool HasMixedUnits = false,
    IReadOnlyList<UnitStockSummaryDto>? UnitBreakdowns = null);

/// <summary>
/// Aggregated stock metrics grouped by resource category (Food, Water, Medicine, etc.).
/// Note: <see cref="UtilisationPercentage"/> represents reserved-to-total stock ratio,
/// not physical warehouse storage capacity. When <see cref="HasMixedUnits"/> is true, quantity
/// fields remain 0 and <see cref="UnitBreakdowns"/> reports accurate totals per unit.
/// </summary>
public record CategoryStockSummaryDto(
    string Category,
    int ItemCount,
    decimal TotalQuantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    decimal UtilisationPercentage,
    int LowStockCount,
    string? PrimaryUnit = null,
    bool HasMixedUnits = false,
    IReadOnlyList<UnitStockSummaryDto>? UnitBreakdowns = null);

/// <summary>
/// Overview of an active unresolved resource shortage derived from pending shortage
/// proposals (never fabricated from low-stock reorder thresholds alone).
/// </summary>
public record ShortageAlertSummaryDto(
    Guid ResourceTypeId,
    string ResourceName,
    string Category,
    decimal DeficitQuantity,
    string Unit,
    int AffectedRequestsCount,
    string SeverityLevel,
    DateTime DetectedAtUtc);
