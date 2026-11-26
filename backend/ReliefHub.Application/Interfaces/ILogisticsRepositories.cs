using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

/// <summary>
/// Repository pattern: Read-only Module C lookup and persistence-context helper contract
/// for cross-module entities (Organisation, CrisisEvent, HouseholdProfile, ResourceMatch recommendations)
/// and safe transaction retry state management without modifying shared interfaces or other modules.
/// </summary>
public interface ILogisticsContextRepository
{
    /// <summary>Finds an organisation by identifier for warehouse/partner ownership validation and naming.</summary>
    Task<Organisation?> GetOrganisationByIdAsync(Guid organisationId, CancellationToken ct = default);

    /// <summary>Finds a crisis event by identifier for warehouse, inventory, and partner request scope validation.</summary>
    Task<CrisisEvent?> GetCrisisEventByIdAsync(Guid crisisEventId, CancellationToken ct = default);

    /// <summary>Finds a household profile by identifier for allocation vulnerability scoring.</summary>
    Task<HouseholdProfile?> GetHouseholdProfileByIdAsync(Guid householdProfileId, CancellationToken ct = default);

    /// <summary>
    /// Checks whether a <c>Pending</c> <c>ResourceMatch</c> <see cref="AiRecommendation"/>
    /// already exists for the specified assistance request so direct allocation or batch commits
    /// cannot bypass pending Human-in-the-Loop review.
    /// </summary>
    Task<bool> HasPendingResourceRecommendationAsync(Guid requestId, CancellationToken ct = default);

    /// <summary>
    /// Retrieves all pending <c>ResourceMatch</c> <see cref="AiRecommendation"/> records
    /// without pagination truncation for genuine active shortage alert reporting in logistics summaries.
    /// </summary>
    Task<List<AiRecommendation>> GetPendingResourceMatchRecommendationsAsync(CancellationToken ct = default);

    /// <summary>
    /// Retrieves non-rejected/non-deferred (<c>Pending</c>, <c>Approved</c>, and <c>Modified</c>)
    /// <c>ResourceMatch</c> <see cref="AiRecommendation"/> records without pagination truncation so
    /// logistics summaries continue reporting unresolved shortages remaining after partial approvals.
    /// </summary>
    Task<List<AiRecommendation>> GetActiveResourceMatchRecommendationsAsync(CancellationToken ct = default);

    /// <summary>
    /// Acquires a transaction-scoped database lock on the target <see cref="AssistanceRequest"/> row
    /// before reading cumulative allocations so concurrent multi-warehouse allocations against the
    /// same request serialize safely and cannot exceed remaining demand.
    /// </summary>
    Task LockRequestForAllocationAsync(Guid requestId, CancellationToken ct = default);

    /// <summary>
    /// Acquires a transaction-scoped database lock on the target <see cref="ResourceAllocation"/> row
    /// so concurrent dispatch scheduling or status transitions against the same allocation serialize safely.
    /// </summary>
    Task LockAllocationForDispatchAsync(Guid allocationId, CancellationToken ct = default);

    /// <summary>
    /// Atomically transitions a <c>Pending</c> <see cref="AiRecommendation"/> to
    /// <paramref name="targetStatus"/> (compare-and-set within the active transaction),
    /// returning <c>false</c> if another concurrent actor already decided it.
    /// </summary>
    Task<bool> TryClaimPendingRecommendationAsync(
        Guid recommendationId,
        RecommendationStatus targetStatus,
        CancellationToken ct = default);

    /// <summary>
    /// Clears any failed/pending tracked entities from the underlying persistence context
    /// before retrying a rolled-back transaction so each retry reads completely fresh state.
    /// </summary>
    Task ResetTrackingAsync(CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for relief ResourceType entities.
/// </summary>
public interface IResourceTypeRepository
{
    /// <summary>Finds a resource type by its unique identifier.</summary>
    Task<ResourceType?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Finds a resource type by its exact name.</summary>
    Task<ResourceType?> GetByNameAsync(string name, CancellationToken ct = default);

    /// <summary>Queries resource types with optional filtering, text search, sorting, and pagination.</summary>
    Task<(List<ResourceType> Items, int TotalCount)> ListAsync(
        ResourceCategory? category = null,
        bool? isPerishable = null,
        string? search = null,
        int page = 1,
        int pageSize = 50,
        string? sortBy = null,
        bool sortDescending = false,
        CancellationToken ct = default);

    /// <summary>Persists a new resource type entity.</summary>
    Task AddAsync(ResourceType resourceType, CancellationToken ct = default);

    /// <summary>Updates an existing resource type entity.</summary>
    Task UpdateAsync(ResourceType resourceType, CancellationToken ct = default);

    /// <summary>Deletes an existing resource type entity.</summary>
    Task DeleteAsync(ResourceType resourceType, CancellationToken ct = default);

    /// <summary>Checks if a resource type exists by identifier.</summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for Warehouse and relief depot entities.
/// </summary>
public interface IWarehouseRepository
{
    /// <summary>Finds a warehouse by its unique identifier.</summary>
    Task<Warehouse?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Queries warehouses with pagination, crisis filtering, district/province filtering, search, and sorting.</summary>
    Task<(List<Warehouse> Items, int TotalCount)> ListAsync(
        Guid? crisisEventId,
        Guid? organisationId,
        string? district,
        string? province,
        string? search,
        bool? isActive,
        int page,
        int pageSize,
        string? sortBy,
        bool sortDescending,
        CancellationToken ct = default);

    /// <summary>Retrieves active warehouses and depots for operational routing and matching.</summary>
    Task<List<Warehouse>> GetActiveDepotsAsync(Guid? crisisEventId = null, CancellationToken ct = default);

    /// <summary>Persists a new warehouse entity.</summary>
    Task AddAsync(Warehouse warehouse, CancellationToken ct = default);

    /// <summary>Updates an existing warehouse entity.</summary>
    Task UpdateAsync(Warehouse warehouse, CancellationToken ct = default);

    /// <summary>Counts active warehouses matching optional crisis event scope.</summary>
    Task<int> CountAsync(Guid? crisisEventId = null, bool? isActive = true, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access and concurrency-aware stock operations for InventoryItem entities.
/// </summary>
public interface IInventoryRepository
{
    /// <summary>Finds an inventory record by its unique identifier.</summary>
    Task<InventoryItem?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Finds an inventory item by specific resource type and warehouse.</summary>
    Task<InventoryItem?> GetByResourceAndWarehouseAsync(Guid resourceTypeId, Guid warehouseId, CancellationToken ct = default);

    /// <summary>Queries inventory records with multi-factor filtering, low-stock evaluation, and pagination.</summary>
    Task<(List<InventoryItem> Items, int TotalCount)> ListAsync(
        Guid? crisisEventId,
        Guid? warehouseId,
        Guid? resourceTypeId,
        ResourceCategory? category,
        bool? lowStock,
        string? search,
        int page,
        int pageSize,
        string? sortBy,
        bool sortDescending,
        CancellationToken ct = default);

    /// <summary>Retrieves items where QuantityAvailable is less than or equal to ReorderLevel.</summary>
    Task<List<InventoryItem>> GetLowStockItemsAsync(
        Guid? warehouseId = null,
        Guid? crisisEventId = null,
        CancellationToken ct = default);

    /// <summary>Retrieves all warehouse inventory records for a resource type with available stock.</summary>
    Task<List<InventoryItem>> GetAvailableStockByResourceTypeAsync(
        Guid resourceTypeId,
        Guid? crisisEventId = null,
        CancellationToken ct = default);

    /// <summary>Persists a new inventory stock record.</summary>
    Task AddAsync(InventoryItem item, CancellationToken ct = default);

    /// <summary>Updates an inventory record using optimistic concurrency token (RowVersion).</summary>
    Task UpdateAsync(InventoryItem item, CancellationToken ct = default);

    /// <summary>Deletes an inventory stock record.</summary>
    Task DeleteAsync(InventoryItem item, CancellationToken ct = default);

    /// <summary>
    /// Concurrency-aware reservation within the active unit of work: safely increases QuantityReserved
    /// using the row version token without committing an independent transaction.
    /// Returns false if concurrency conflict occurs or available stock is insufficient.
    /// </summary>
    Task<bool> TryReserveStockAsync(Guid inventoryItemId, decimal quantity, byte[] rowVersion, CancellationToken ct = default);

    /// <summary>
    /// Concurrency-aware stock release within the active unit of work: safely decreases QuantityReserved
    /// using the row version token without committing an independent transaction.
    /// Returns false if concurrency conflict occurs or reserved stock is insufficient.
    /// </summary>
    Task<bool> TryReleaseStockAsync(Guid inventoryItemId, decimal quantity, byte[] rowVersion, CancellationToken ct = default);

    /// <summary>
    /// Concurrency-aware stock consumption within the active unit of work: safely decreases both
    /// QuantityTotal and QuantityReserved using the row version token without committing an independent transaction.
    /// Returns false if concurrency conflict occurs or reserved/total stock is insufficient.
    /// </summary>
    Task<bool> TryConsumeStockAsync(Guid inventoryItemId, decimal quantity, byte[] rowVersion, CancellationToken ct = default);

    /// <summary>
    /// Returns unpaginated inventory aggregates (TotalItems, TotalQuantity, ReservedQuantity)
    /// for a single warehouse, optionally scoped by crisis event.
    /// </summary>
    Task<(int TotalItems, decimal TotalQuantity, decimal ReservedQuantity)> GetWarehouseAggregateAsync(
        Guid warehouseId,
        Guid? crisisEventId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Returns unpaginated inventory aggregates (TotalItems, TotalQuantity, ReservedQuantity)
    /// grouped by WarehouseId for a batch of warehouses in a single query.
    /// </summary>
    Task<Dictionary<Guid, (int TotalItems, decimal TotalQuantity, decimal ReservedQuantity)>> GetWarehouseAggregatesAsync(
        IEnumerable<Guid> warehouseIds,
        Guid? crisisEventId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Returns unpaginated inventory aggregates grouped by <c>(WarehouseId, ResourceCategory, Unit)</c>
    /// so summary services can aggregate accurately per homogeneous unit without mixing incompatible units
    /// and without pagination truncation.
    /// </summary>
    Task<List<(Guid WarehouseId, ResourceCategory Category, string Unit, int ItemCount, decimal TotalQuantity, decimal ReservedQuantity, int LowStockCount)>> GetUnitAwareSummaryBreakdownAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default);

    /// <summary>Calculates aggregated totals (TotalQuantity, ReservedQuantity, AvailableQuantity, LowStockCount).</summary>
    Task<(decimal TotalQuantity, decimal ReservedQuantity, decimal AvailableQuantity, int LowStockCount)> GetSummaryTotalsAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for ResourceAllocation entities and shortage tracking.
/// </summary>
public interface IResourceAllocationRepository
{
    /// <summary>Finds an allocation by its unique identifier.</summary>
    Task<ResourceAllocation?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Retrieves all allocations linked to an assistance request.</summary>
    Task<List<ResourceAllocation>> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default);

    /// <summary>Retrieves allocations associated with a specific inventory stock record.</summary>
    Task<List<ResourceAllocation>> GetByInventoryItemIdAsync(Guid inventoryItemId, CancellationToken ct = default);

    /// <summary>Queries allocations with filtering, text search (applied before pagination), sorting, and pagination.</summary>
    Task<(List<ResourceAllocation> Items, int TotalCount)> ListAsync(
        Guid? requestId,
        Guid? inventoryItemId,
        Guid? warehouseId,
        AllocationStatus? status,
        string? search,
        int page,
        int pageSize,
        string? sortBy,
        bool sortDescending,
        CancellationToken ct = default);

    /// <summary>Finds alternative allocations created to address shortages of a primary allocation.</summary>
    Task<List<ResourceAllocation>> GetAlternativesForAllocationAsync(Guid primaryAllocationId, CancellationToken ct = default);

    /// <summary>Counts active allocations (Allocated or Dispatched) for capacity calculations.</summary>
    Task<int> GetActiveAllocationsCountAsync(Guid? warehouseId = null, CancellationToken ct = default);

    /// <summary>Returns unpaginated allocation counts grouped by <see cref="AllocationStatus"/>.</summary>
    Task<Dictionary<AllocationStatus, int>> GetStatusCountsAsync(Guid? crisisEventId = null, CancellationToken ct = default);

    /// <summary>Persists a new resource allocation entity.</summary>
    Task AddAsync(ResourceAllocation allocation, CancellationToken ct = default);

    /// <summary>Persists multiple allocation entities in a single operation.</summary>
    Task AddRangeAsync(IEnumerable<ResourceAllocation> allocations, CancellationToken ct = default);

    /// <summary>Updates an existing allocation entity.</summary>
    Task UpdateAsync(ResourceAllocation allocation, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for DispatchRecord entities.
/// </summary>
public interface IDispatchRecordRepository
{
    /// <summary>Finds a dispatch record by its unique identifier.</summary>
    Task<DispatchRecord?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Finds the dispatch record associated with a resource allocation.</summary>
    Task<DispatchRecord?> GetByAllocationIdAsync(Guid resourceAllocationId, CancellationToken ct = default);

    /// <summary>Queries dispatch runs with lifecycle status filtering and driver search.</summary>
    Task<(List<DispatchRecord> Items, int TotalCount)> ListAsync(
        Guid? resourceAllocationId,
        DispatchStatus? status,
        string? search,
        int page,
        int pageSize,
        string? sortBy,
        bool sortDescending,
        CancellationToken ct = default);

    /// <summary>Counts pending or in-transit dispatch runs.</summary>
    Task<int> GetPendingDispatchesCountAsync(CancellationToken ct = default);

    /// <summary>Returns unpaginated dispatch record counts grouped by <see cref="DispatchStatus"/>.</summary>
    Task<Dictionary<DispatchStatus, int>> GetStatusCountsAsync(Guid? crisisEventId = null, CancellationToken ct = default);

    /// <summary>Persists a new dispatch record.</summary>
    Task AddAsync(DispatchRecord record, CancellationToken ct = default);

    /// <summary>Updates an existing dispatch record.</summary>
    Task UpdateAsync(DispatchRecord record, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for inter-agency PartnerRequest entities.
/// </summary>
public interface IPartnerRequestRepository
{
    /// <summary>Finds a partner request by its unique identifier.</summary>
    Task<PartnerRequest?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Queries partner coordination requests with multi-organization filtering and status filters.</summary>
    Task<(List<PartnerRequest> Items, int TotalCount)> ListAsync(
        Guid? crisisEventId,
        Guid? toOrganisationId,
        Guid? fromOrganisationId,
        PartnerRequestType? type,
        PartnerRequestStatus? status,
        string? search,
        int page,
        int pageSize,
        string? sortBy,
        bool sortDescending,
        CancellationToken ct = default,
        Guid? involvedOrganisationId = null);

    /// <summary>Counts pending requests awaiting response for a partner organisation.</summary>
    Task<int> GetPendingCountAsync(Guid? toOrganisationId = null, CancellationToken ct = default);

    /// <summary>Retrieves unpaginated pending resource-type partner requests for summary/shortage alignment.</summary>
    Task<List<PartnerRequest>> GetPendingResourceRequestsAsync(Guid? crisisEventId = null, CancellationToken ct = default);

    /// <summary>Persists a new partner request entity.</summary>
    Task AddAsync(PartnerRequest request, CancellationToken ct = default);

    /// <summary>Updates an existing partner request entity.</summary>
    Task UpdateAsync(PartnerRequest request, CancellationToken ct = default);
}
