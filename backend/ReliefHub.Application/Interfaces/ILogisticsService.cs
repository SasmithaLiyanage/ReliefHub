using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

// ============================================================
//  Phase 3.3 – Resource Type and Warehouse Management
// ============================================================

/// <summary>
/// Application service interface for resource type catalogue management (Phase 3.3).
/// Governs CRUD operations, paginated querying, duplicate prevention, and safe deletion checks.
/// </summary>
public interface IResourceTypeService
{
    /// <summary>Returns a paginated, filtered, sorted list of resource types.</summary>
    Task<PagedResult<ResourceTypeDto>> ListAsync(
        ResourceTypeFilterParams filters,
        CancellationToken ct = default);

    /// <summary>Returns a single resource type by identifier, or throws 404.</summary>
    Task<ResourceTypeDto> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Creates a new resource type. Throws 409 if a type with the same name already exists.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task<ResourceTypeDto> CreateAsync(
        CreateResourceTypeRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Updates an existing resource type by identifier.
    /// Throws 404 if not found, 409 if the new name conflicts with another type.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task<ResourceTypeDto> UpdateAsync(
        Guid id,
        UpdateResourceTypeRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Deletes a resource type. Throws 409 if any inventory item references this type.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task DeleteAsync(
        Guid id,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);
}

/// <summary>
/// Application service interface for warehouse and relief depot management (Phase 3.3).
/// Governs CRUD operations, geospatial data validation, and safe deactivation checks.
/// </summary>
public interface IWarehouseService
{
    /// <summary>Returns a paginated, filtered, sorted list of warehouses.</summary>
    Task<PagedResult<WarehouseDto>> ListAsync(
        WarehouseFilterParams filters,
        CancellationToken ct = default);

    /// <summary>Returns a single warehouse by identifier, or throws 404.</summary>
    Task<WarehouseDto> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Returns lightweight depot summaries for active operational depots.</summary>
    Task<IReadOnlyList<ResourceDepotDto>> GetActiveDepotsAsync(
        Guid? crisisEventId,
        CancellationToken ct = default);

    /// <summary>
    /// Creates a new warehouse or relief depot after validating OrganisationId and CrisisEventId.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task<WarehouseDto> CreateAsync(
        CreateWarehouseRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Updates an existing warehouse. Throws 404 if not found or CrisisEventId is invalid.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task<WarehouseDto> UpdateAsync(
        Guid id,
        UpdateWarehouseRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Deactivates a warehouse (soft delete via IsActive=false).
    /// Throws 409 if the warehouse holds stock, has active reservations, or has active allocations.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task DeactivateAsync(
        Guid id,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);
}

// ============================================================
//  Phase 3.4 – Inventory and Stock Management
// ============================================================

/// <summary>
/// Application service interface for inventory and stock management (Phase 3.4).
/// Governs CRUD, stock adjustments, concurrency-safe reservations, and replenishment detection.
/// </summary>
public interface IInventoryService
{
    /// <summary>Returns a paginated, filtered inventory list with low-stock indicators.</summary>
    Task<PagedResult<InventoryItemDto>> ListAsync(
        InventoryFilterParams filters,
        CancellationToken ct = default);

    /// <summary>Returns a paginated, flattened resource list aligned with the frontend Resource contract.</summary>
    Task<PagedResult<ResourceDto>> ListResourcesAsync(
        InventoryFilterParams filters,
        CancellationToken ct = default);

    /// <summary>Returns a single inventory item by identifier, or throws 404.</summary>
    Task<InventoryItemDto> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Returns a single flattened resource representation by inventory identifier, or throws 404.</summary>
    Task<ResourceDto> GetResourceByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Returns all inventory items for a given resource type that have available stock,
    /// ordered by available quantity descending. Used by the allocation proposal flow.
    /// </summary>
    Task<IReadOnlyList<InventoryItemDto>> GetAvailableByResourceTypeAsync(
        Guid resourceTypeId,
        Guid? crisisEventId,
        CancellationToken ct = default);

    /// <summary>Returns items whose QuantityAvailable is at or below ReorderLevel.</summary>
    Task<IReadOnlyList<InventoryItemDto>> GetLowStockItemsAsync(
        Guid? warehouseId,
        Guid? crisisEventId,
        CancellationToken ct = default);

    /// <summary>
    /// Creates a new inventory item (resource type + warehouse combination).
    /// Throws 409 if a record already exists for the same ResourceTypeId + WarehouseId pair.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task<InventoryItemDto> CreateAsync(
        CreateInventoryItemRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Updates inventory thresholds using optimistic concurrency (RowVersion).
    /// Throws 409 on concurrency conflict. Throws 422 if QuantityTotal would
    /// drop below QuantityReserved.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task<InventoryItemDto> UpdateAsync(
        Guid id,
        UpdateInventoryItemRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Applies a stock adjustment (restock or write-off) using optimistic concurrency.
    /// Positive delta = restock. Negative delta = write-off.
    /// Throws 422 if the resulting QuantityTotal would become negative or drop below QuantityReserved.
    /// Throws 409 on concurrency conflict.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task<InventoryItemDto> AdjustStockAsync(
        Guid id,
        StockAdjustmentRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Standalone concurrency-aware stock reservation with bounded retries.
    /// Wraps each attempt in a unit-of-work transaction and commits on success.
    /// Throws 409 if available stock is insufficient or retries are exhausted.
    /// </summary>
    Task<InventoryItemDto> ReserveStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        int maxRetries = 3,
        CancellationToken ct = default);

    /// <summary>
    /// Reserves stock inside an already active caller-managed unit-of-work transaction
    /// without starting a nested transaction or issuing an independent commit.
    /// Designed for atomic allocation creation + stock reservation in Phase 3.5.
    /// </summary>
    Task<InventoryItemDto> ReserveStockInTransactionAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[]? expectedRowVersion = null,
        Guid? actorId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Standalone concurrency-aware stock release with bounded retries.
    /// Releases previously reserved stock back to available pool using RowVersion.
    /// </summary>
    Task<InventoryItemDto> ReleaseStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        int maxRetries = 3,
        CancellationToken ct = default);

    /// <summary>
    /// Releases previously reserved stock inside an already active caller-managed transaction
    /// without starting a nested transaction or issuing an independent commit.
    /// </summary>
    Task<InventoryItemDto> ReleaseStockInTransactionAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[]? expectedRowVersion = null,
        Guid? actorId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Standalone concurrency-aware stock consumption with bounded retries.
    /// Decrements both QuantityTotal and QuantityReserved using RowVersion.
    /// </summary>
    Task<InventoryItemDto> ConsumeStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        int maxRetries = 3,
        CancellationToken ct = default);

    /// <summary>
    /// Consumes reserved stock inside an already active caller-managed transaction
    /// without starting a nested transaction or issuing an independent commit.
    /// </summary>
    Task<InventoryItemDto> ConsumeStockInTransactionAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[]? expectedRowVersion = null,
        Guid? actorId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Permanently deletes an inventory item.
    /// Throws 409 if QuantityTotal &gt; 0, QuantityReserved &gt; 0, dependent allocation records exist,
    /// or an optional <paramref name="expectedRowVersion"/> token is stale.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task DeleteAsync(
        Guid id,
        Guid actorId,
        UserRole actorRole,
        byte[]? expectedRowVersion = null,
        CancellationToken ct = default);
}
