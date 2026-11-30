using System.ComponentModel.DataAnnotations;
using ReliefHub.Application.Common;

namespace ReliefHub.Application.DTOs.Logistics;

/// <summary>
/// Flattened relief resource representation strictly matching the frontend Resource interface.
/// Combines inventory quantities with parent resource type and depot information.
/// </summary>
public record ResourceDto(
    Guid Id,
    string Name,
    string Type,
    Guid DepotId,
    string DepotName,
    GeoLocation DepotLocation,
    decimal TotalQuantity,
    decimal AllocatedQuantity,
    decimal AvailableQuantity,
    decimal ReorderLevel,
    string Unit,
    DateTime? LastRestocked,
    Guid? CrisisEventId,
    byte[]? RowVersion);

/// <summary>
/// Detailed inventory item representation reflecting internal warehouse tracking.
/// </summary>
public record InventoryItemDto(
    Guid Id,
    Guid ResourceTypeId,
    string ResourceName,
    string ResourceCategory,
    string Unit,
    bool IsPerishable,
    Guid WarehouseId,
    string WarehouseName,
    Guid? CrisisEventId,
    string? District,
    string? Province,
    decimal QuantityTotal,
    decimal QuantityReserved,
    decimal QuantityAvailable,
    decimal ReorderLevel,
    bool IsLowStock,
    DateTime? LastRestockedUtc,
    byte[] RowVersion);

/// <summary>
/// Request payload to add an initial inventory item or resource stock to a warehouse.
/// </summary>
public record CreateInventoryItemRequest
{
    [Required]
    public Guid ResourceTypeId { get; init; }

    [Required]
    public Guid WarehouseId { get; init; }

    public Guid? CrisisEventId { get; init; }

    [Range(0, 100000000, ErrorMessage = "Total quantity must be non-negative.")]
    public decimal QuantityTotal { get; init; }

    [Range(0, 100000000, ErrorMessage = "Reorder level must be non-negative.")]
    public decimal ReorderLevel { get; init; }

    [MaxLength(100)]
    public string? District { get; init; }

    [MaxLength(100)]
    public string? Province { get; init; }
}

/// <summary>
/// Request payload to update inventory thresholds or baseline quantities.
/// Enforces optimistic concurrency token (RowVersion).
/// </summary>
public record UpdateInventoryItemRequest
{
    [Range(0, 100000000, ErrorMessage = "Total quantity must be non-negative.")]
    public decimal QuantityTotal { get; init; }

    [Range(0, 100000000, ErrorMessage = "Reorder level must be non-negative.")]
    public decimal ReorderLevel { get; init; }

    [Required(ErrorMessage = "RowVersion concurrency token is required.")]
    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
}

/// <summary>
/// Request payload to safely increment or decrement inventory stock.
/// </summary>
public record StockAdjustmentRequest
{
    /// <summary>
    /// Positive value to restock, negative value to write off/reduce.
    /// </summary>
    [Required]
    public decimal QuantityDelta { get; init; }

    [MaxLength(500)]
    public string? Reason { get; init; }

    [Required(ErrorMessage = "RowVersion concurrency token is required.")]
    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
}

/// <summary>
/// Filtering, search, and pagination parameters for inventory queries.
/// </summary>
public record InventoryFilterParams(
    Guid? CrisisEventId = null,
    Guid? WarehouseId = null,
    Guid? ResourceTypeId = null,
    string? Category = null,
    string? Type = null,
    bool? LowStock = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 50,
    string? SortBy = null,
    bool SortDescending = false);
