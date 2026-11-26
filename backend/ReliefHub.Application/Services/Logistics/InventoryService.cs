using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Logistics;

/// <summary>
/// Repository + Observer pattern: Application service managing inventory items and
/// concurrency-safe stock operations for relief resources.
/// <para>
/// Enforces quantity invariants (<c>QuantityTotal &gt;= 0</c>, <c>QuantityReserved &gt;= 0</c>,
/// <c>QuantityReserved &lt;= QuantityTotal</c>), duplicate record prevention, optimistic
/// concurrency via <c>RowVersion</c>, bounded retries for standalone stock mutations, and
/// transaction-participating overloads so allocation approval executes atomically alongside
/// <see cref="IAuditService"/> and <see cref="IOutbox"/> inside a single <see cref="IUnitOfWork"/> transaction.
/// </para>
/// </summary>
public class InventoryService : IInventoryService
{
    // ----------------------------------------------------------------
    //  Constants
    // ----------------------------------------------------------------

    /// <summary>Default maximum retries for optimistic concurrency on standalone stock mutations.</summary>
    private const int DefaultMaxRetries = 3;

    /// <summary>Prefix shared with AppDbContext.ExecuteInTransactionAsync concurrency exceptions.</summary>
    private const string ConcurrencyConflictPrefix = "Concurrency conflict:";

    // ----------------------------------------------------------------
    //  Dependencies
    // ----------------------------------------------------------------

    private readonly IInventoryRepository          _inventoryRepo;
    private readonly IResourceTypeRepository       _resourceTypeRepo;
    private readonly IWarehouseRepository          _warehouseRepo;
    private readonly IResourceAllocationRepository _allocationRepo;
    private readonly ILogisticsContextRepository   _contextRepo;
    private readonly IUserRepository               _userRepo;
    private readonly IUnitOfWork                   _uow;
    private readonly IAuditService                 _auditService;
    private readonly IOutbox                       _outbox;

    /// <summary>Initialises InventoryService with all required dependencies.</summary>
    public InventoryService(
        IInventoryRepository          inventoryRepo,
        IResourceTypeRepository       resourceTypeRepo,
        IWarehouseRepository          warehouseRepo,
        IResourceAllocationRepository allocationRepo,
        ILogisticsContextRepository   contextRepo,
        IUserRepository               userRepo,
        IUnitOfWork                   uow,
        IAuditService                 auditService,
        IOutbox                       outbox)
    {
        _inventoryRepo    = inventoryRepo;
        _resourceTypeRepo = resourceTypeRepo;
        _warehouseRepo    = warehouseRepo;
        _allocationRepo   = allocationRepo;
        _contextRepo      = contextRepo;
        _userRepo         = userRepo;
        _uow              = uow;
        _auditService     = auditService;
        _outbox           = outbox;
    }

    // ================================================================
    //  Read operations
    // ================================================================

    /// <summary>
    /// Returns a paginated, filtered inventory list with low-stock indicators.
    /// Supports filtering by warehouse, resource type, category/type, text search,
    /// low-stock flag, and sorting.
    /// </summary>
    public async Task<PagedResult<InventoryItemDto>> ListAsync(
        InventoryFilterParams filters,
        CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(filters.Page, filters.PageSize);
        var categoryEnum     = ParseCategoryFilter(filters);

        var (items, total) = await _inventoryRepo.ListAsync(
            crisisEventId:  filters.CrisisEventId,
            warehouseId:    filters.WarehouseId,
            resourceTypeId: filters.ResourceTypeId,
            category:       categoryEnum,
            lowStock:       filters.LowStock,
            search:         filters.Search?.Trim(),
            page:           page,
            pageSize:       pageSize,
            sortBy:         filters.SortBy,
            sortDescending: filters.SortDescending,
            ct:             ct);

        var dtos = new List<InventoryItemDto>(items.Count);
        foreach (var item in items)
        {
            dtos.Add(await MapToDtoAsync(item, ct));
        }

        return new PagedResult<InventoryItemDto>(dtos.AsReadOnly(), total, page, pageSize);
    }

    /// <summary>
    /// Returns a paginated, flattened resource list matching the frontend <c>Resource</c> contract
    /// (<c>GET /api/resources</c>).
    /// </summary>
    public async Task<PagedResult<ResourceDto>> ListResourcesAsync(
        InventoryFilterParams filters,
        CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(filters.Page, filters.PageSize);
        var categoryEnum     = ParseCategoryFilter(filters);

        var (items, total) = await _inventoryRepo.ListAsync(
            crisisEventId:  filters.CrisisEventId,
            warehouseId:    filters.WarehouseId,
            resourceTypeId: filters.ResourceTypeId,
            category:       categoryEnum,
            lowStock:       filters.LowStock,
            search:         filters.Search?.Trim(),
            page:           page,
            pageSize:       pageSize,
            sortBy:         filters.SortBy,
            sortDescending: filters.SortDescending,
            ct:             ct);

        var dtos = new List<ResourceDto>(items.Count);
        foreach (var item in items)
        {
            dtos.Add(await MapToResourceDtoAsync(item, ct));
        }

        return new PagedResult<ResourceDto>(dtos.AsReadOnly(), total, page, pageSize);
    }

    /// <summary>Returns a single inventory item by identifier. Throws 404 when not found.</summary>
    public async Task<InventoryItemDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var item = await _inventoryRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, $"Inventory item '{id}' was not found.");

        return await MapToDtoAsync(item, ct);
    }

    /// <summary>Returns a single flattened <see cref="ResourceDto"/> by inventory identifier. Throws 404 when not found.</summary>
    public async Task<ResourceDto> GetResourceByIdAsync(Guid id, CancellationToken ct = default)
    {
        var item = await _inventoryRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, $"Inventory item '{id}' was not found.");

        return await MapToResourceDtoAsync(item, ct);
    }

    /// <summary>
    /// Returns all inventory items for a resource type with available stock,
    /// ordered by available quantity descending. Used by allocation proposals.
    /// </summary>
    public async Task<IReadOnlyList<InventoryItemDto>> GetAvailableByResourceTypeAsync(
        Guid resourceTypeId,
        Guid? crisisEventId,
        CancellationToken ct = default)
    {
        var items = await _inventoryRepo.GetAvailableStockByResourceTypeAsync(
            resourceTypeId, crisisEventId, ct);

        var dtos = new List<InventoryItemDto>(items.Count);
        foreach (var item in items)
        {
            dtos.Add(await MapToDtoAsync(item, ct));
        }

        return dtos
            .OrderByDescending(d => d.QuantityAvailable)
            .ToList()
            .AsReadOnly();
    }

    /// <summary>Returns all inventory items whose available stock is at or below their reorder level.</summary>
    public async Task<IReadOnlyList<InventoryItemDto>> GetLowStockItemsAsync(
        Guid? warehouseId,
        Guid? crisisEventId,
        CancellationToken ct = default)
    {
        var items = await _inventoryRepo.GetLowStockItemsAsync(warehouseId, crisisEventId, ct);
        var dtos  = new List<InventoryItemDto>(items.Count);
        foreach (var item in items)
        {
            dtos.Add(await MapToDtoAsync(item, ct));
        }

        return dtos.AsReadOnly();
    }

    // ================================================================
    //  Create
    // ================================================================

    /// <summary>
    /// Creates a new inventory item (resource type × warehouse) inside a transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Validates referenced ResourceTypeId, WarehouseId, optional CrisisEventId,
    /// non-negative quantities, and prevents duplicate (ResourceTypeId, WarehouseId) pairs.
    /// </summary>
    public async Task<InventoryItemDto> CreateAsync(
        CreateInventoryItemRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (request.ResourceTypeId == Guid.Empty)
            throw new AppException(422, "A valid ResourceTypeId is required.");

        if (request.WarehouseId == Guid.Empty)
            throw new AppException(422, "A valid WarehouseId is required.");

        if (request.CrisisEventId == Guid.Empty)
            throw new AppException(422, "CrisisEventId cannot be an empty GUID when provided.");

        if (request.QuantityTotal < 0m)
            throw new AppException(422, "QuantityTotal cannot be negative.");

        if (request.ReorderLevel < 0m)
            throw new AppException(422, "ReorderLevel cannot be negative.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var resourceType = await _resourceTypeRepo.GetByIdAsync(request.ResourceTypeId, innerCt)
                ?? throw new AppException(404, $"Resource type '{request.ResourceTypeId}' was not found.");

            var warehouse = await _warehouseRepo.GetByIdAsync(request.WarehouseId, innerCt)
                ?? throw new AppException(404, $"Warehouse '{request.WarehouseId}' was not found.");

            if (!warehouse.IsActive)
                throw new AppException(409, $"Warehouse '{warehouse.Name}' is inactive and cannot receive inventory.");

            if (request.CrisisEventId.HasValue)
            {
                _ = await _contextRepo.GetCrisisEventByIdAsync(request.CrisisEventId.Value, innerCt)
                    ?? throw new AppException(404, $"Crisis event '{request.CrisisEventId.Value}' was not found.");
            }

            var existing = await _inventoryRepo.GetByResourceAndWarehouseAsync(
                request.ResourceTypeId, request.WarehouseId, innerCt);
            if (existing is not null)
                throw new AppException(409,
                    $"An inventory record for '{resourceType.Name}' at '{warehouse.Name}' already exists (Id: {existing.Id}).");

            var entity = new InventoryItem
            {
                Id               = Guid.NewGuid(),
                ResourceTypeId   = request.ResourceTypeId,
                WarehouseId      = request.WarehouseId,
                CrisisEventId    = request.CrisisEventId,
                District         = request.District?.Trim() ?? warehouse.District,
                Province         = request.Province?.Trim() ?? warehouse.Province,
                QuantityTotal    = request.QuantityTotal,
                QuantityReserved = 0m,
                ReorderLevel     = request.ReorderLevel,
                LastRestockedUtc = request.QuantityTotal > 0m ? DateTime.UtcNow : null,
                RowVersion       = Array.Empty<byte>(),
            };

            EnforceQuantityInvariants(entity.QuantityTotal, entity.QuantityReserved);

            await _inventoryRepo.AddAsync(entity, innerCt);

            var dto = MapToDto(entity, resourceType, warehouse);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "INVENTORY_CREATED", "InventoryItem", entity.Id.ToString(),
                $"Created inventory: {resourceType.Name} at {warehouse.Name} — {entity.QuantityTotal} {resourceType.Unit}",
                newValue: JsonSerializer.Serialize(new { entity.QuantityTotal, entity.QuantityReserved, entity.ReorderLevel }),
                ct: innerCt);

            await EnqueueInventoryChangedEventAsync(entity, LogisticsEventTypes.InventoryCreated, innerCt);

            if (entity.QuantityAvailable <= entity.ReorderLevel)
                await EnqueueLowStockAlertEventAsync(entity, resourceType.Name, innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return dto;
        }, ct);
    }

    // ================================================================
    //  Update (thresholds / quantity baseline)
    // ================================================================

    /// <summary>
    /// Updates inventory thresholds and baseline total using optimistic concurrency (<c>RowVersion</c>)
    /// inside a unit-of-work transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Throws 404 if not found, 409 on stale row version conflict, 422 on invariant violation.
    /// </summary>
    public async Task<InventoryItemDto> UpdateAsync(
        Guid id,
        UpdateInventoryItemRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (request.QuantityTotal < 0m)
            throw new AppException(422, "QuantityTotal cannot be negative.");

        if (request.ReorderLevel < 0m)
            throw new AppException(422, "ReorderLevel cannot be negative.");

        if (request.RowVersion is null || request.RowVersion.Length == 0)
            throw new AppException(422, "RowVersion concurrency token is required.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var entity = await _inventoryRepo.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, $"Inventory item '{id}' was not found.");

            VerifyRowVersionMatch(entity.RowVersion, request.RowVersion);
            EnforceQuantityInvariants(request.QuantityTotal, entity.QuantityReserved);

            decimal oldTotal        = entity.QuantityTotal;
            decimal oldAvailable    = entity.QuantityAvailable;
            decimal oldReorderLevel = entity.ReorderLevel;
            bool    wasLowStock     = oldAvailable <= oldReorderLevel;

            string oldSnapshot = JsonSerializer.Serialize(new
            {
                entity.QuantityTotal,
                entity.QuantityReserved,
                entity.ReorderLevel
            });

            entity.RowVersion    = request.RowVersion;
            entity.QuantityTotal = request.QuantityTotal;
            entity.ReorderLevel  = request.ReorderLevel;

            if (request.QuantityTotal > oldTotal)
                entity.LastRestockedUtc = DateTime.UtcNow;

            await _inventoryRepo.UpdateAsync(entity, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "INVENTORY_UPDATED", "InventoryItem", entity.Id.ToString(),
                "Updated inventory thresholds/quantities",
                originalValue: oldSnapshot,
                newValue: JsonSerializer.Serialize(new
                {
                    entity.QuantityTotal,
                    entity.QuantityReserved,
                    entity.ReorderLevel
                }),
                ct: innerCt);

            await EnqueueInventoryChangedEventAsync(entity, LogisticsEventTypes.InventoryUpdated, innerCt);

            bool isNowLowStock = entity.QuantityAvailable <= entity.ReorderLevel;
            if (isNowLowStock && (!wasLowStock || entity.QuantityAvailable < oldAvailable))
            {
                var rt = await _resourceTypeRepo.GetByIdAsync(entity.ResourceTypeId, innerCt);
                await EnqueueLowStockAlertEventAsync(entity, rt?.Name, innerCt);
            }

            await _uow.SaveChangesAsync(innerCt);
            return await MapToDtoAsync(entity, innerCt);
        }, ct);
    }

    // ================================================================
    //  Stock Adjustment
    // ================================================================

    /// <summary>
    /// Applies a delta adjustment to <c>QuantityTotal</c> (positive = restock, negative = write-off)
    /// using optimistic concurrency (<c>RowVersion</c>) inside a unit-of-work transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Throws 422 if delta is zero or resulting invariants fail, 409 on RowVersion conflict.
    /// </summary>
    public async Task<InventoryItemDto> AdjustStockAsync(
        Guid id,
        StockAdjustmentRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (request.QuantityDelta == 0m)
            throw new AppException(422, "QuantityDelta must be non-zero.");

        if (request.RowVersion is null || request.RowVersion.Length == 0)
            throw new AppException(422, "RowVersion concurrency token is required.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var entity = await _inventoryRepo.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, $"Inventory item '{id}' was not found.");

            VerifyRowVersionMatch(entity.RowVersion, request.RowVersion);

            decimal oldTotal     = entity.QuantityTotal;
            decimal oldAvailable = entity.QuantityAvailable;
            bool    wasLowStock  = oldAvailable <= entity.ReorderLevel;
            decimal newTotal     = oldTotal + request.QuantityDelta;

            EnforceQuantityInvariants(newTotal, entity.QuantityReserved);

            entity.RowVersion    = request.RowVersion;
            entity.QuantityTotal = newTotal;

            if (request.QuantityDelta > 0m)
                entity.LastRestockedUtc = DateTime.UtcNow;

            await _inventoryRepo.UpdateAsync(entity, innerCt);

            string direction = request.QuantityDelta > 0m ? "Restocked" : "Written off";
            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "STOCK_ADJUSTED", "InventoryItem", entity.Id.ToString(),
                $"{direction} {Math.Abs(request.QuantityDelta)} units. Reason: {request.Reason ?? "unspecified"}.",
                originalValue: JsonSerializer.Serialize(new { QuantityTotal = oldTotal, QuantityAvailable = oldAvailable }),
                newValue: JsonSerializer.Serialize(new { entity.QuantityTotal, entity.QuantityAvailable }),
                ct: innerCt);

            await EnqueueInventoryChangedEventAsync(entity, LogisticsEventTypes.StockAdjusted, innerCt);

            bool isNowLowStock = entity.QuantityAvailable <= entity.ReorderLevel;
            if (isNowLowStock && (request.QuantityDelta < 0m || !wasLowStock))
            {
                var rt = await _resourceTypeRepo.GetByIdAsync(entity.ResourceTypeId, innerCt);
                await EnqueueLowStockAlertEventAsync(entity, rt?.Name, innerCt);
            }

            await _uow.SaveChangesAsync(innerCt);
            return await MapToDtoAsync(entity, innerCt);
        }, ct);
    }

    // ================================================================
    //  Concurrency-safe stock operations (Standalone + Transaction-Participating)
    // ================================================================

    /// <summary>
    /// Standalone concurrency-aware stock reservation with bounded retry.
    /// Wraps each retry attempt cleanly in its own <see cref="IUnitOfWork.ExecuteInTransactionAsync"/>
    /// scope and commits once succeeded. Throws 409 if stock is insufficient or retries exhaust.
    /// </summary>
    public Task<InventoryItemDto> ReserveStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        int maxRetries = DefaultMaxRetries,
        CancellationToken ct = default)
        => ExecuteWithConcurrencyRetryAsync(
            inventoryItemId,
            quantity,
            maxRetries,
            operationName: "reserve",
            operation: innerCt => ReserveStockInTransactionAsync(inventoryItemId, quantity, null, null, innerCt),
            ct);

    /// <summary>
    /// Reserves stock inside an already active caller-managed unit-of-work transaction
    /// without starting a nested transaction or calling <c>SaveChangesAsync</c>.
    /// Enables atomic <c>ResourceAllocation</c> persistence + stock reservation in Phase 3.5.
    /// </summary>
    public async Task<InventoryItemDto> ReserveStockInTransactionAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[]? expectedRowVersion = null,
        Guid? actorId = null,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
            throw new AppException(422, "Reservation quantity must be greater than zero.");

        var item = await _inventoryRepo.GetByIdAsync(inventoryItemId, ct)
            ?? throw new AppException(404, $"Inventory item '{inventoryItemId}' was not found.");

        EnforceQuantityInvariants(item.QuantityTotal, item.QuantityReserved);

        byte[] rowVersion = ResolveConcurrencyToken(item.RowVersion, expectedRowVersion);

        if (item.QuantityAvailable < quantity)
            throw new AppException(409,
                $"Insufficient available stock. Requested: {quantity}, " +
                $"available: {item.QuantityAvailable} (total: {item.QuantityTotal}, " +
                $"reserved: {item.QuantityReserved}).");

        decimal beforeReserved  = item.QuantityReserved;
        decimal beforeAvailable = item.QuantityAvailable;
        decimal afterReserved   = beforeReserved + quantity;
        decimal afterAvailable  = beforeAvailable - quantity;

        bool staged = await _inventoryRepo.TryReserveStockAsync(inventoryItemId, quantity, rowVersion, ct);
        if (!staged)
            throw new AppException(409, $"{ConcurrencyConflictPrefix} Inventory item '{inventoryItemId}' could not be reserved.");

        await _auditService.RecordAsync(
            actorId, actorId.HasValue ? null : "System", null,
            "STOCK_RESERVED", "InventoryItem", inventoryItemId.ToString(),
            $"Reserved {quantity} units. Remaining available: {afterAvailable}.",
            originalValue: JsonSerializer.Serialize(new { QuantityReserved = beforeReserved, QuantityAvailable = beforeAvailable }),
            newValue: JsonSerializer.Serialize(new { QuantityReserved = afterReserved, QuantityAvailable = afterAvailable }),
            ct: ct);

        await EnqueueInventoryChangedEventAsync(
            item.Id, item.ResourceTypeId, item.WarehouseId,
            item.QuantityTotal, afterReserved, afterAvailable, item.ReorderLevel,
            LogisticsEventTypes.StockReserved,
            ct);

        if (afterAvailable <= item.ReorderLevel)
        {
            var rt = await _resourceTypeRepo.GetByIdAsync(item.ResourceTypeId, ct);
            await EnqueueLowStockAlertEventAsync(item.Id, item.ResourceTypeId, rt?.Name, item.WarehouseId, afterAvailable, item.ReorderLevel, ct);
        }

        return await BuildUpdatedDtoAsync(item, item.QuantityTotal, afterReserved, ct);
    }

    /// <summary>
    /// Standalone concurrency-aware stock release with bounded retry.
    /// Wraps each attempt in <see cref="IUnitOfWork.ExecuteInTransactionAsync"/> using <c>RowVersion</c>.
    /// </summary>
    public Task<InventoryItemDto> ReleaseStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        int maxRetries = DefaultMaxRetries,
        CancellationToken ct = default)
        => ExecuteWithConcurrencyRetryAsync(
            inventoryItemId,
            quantity,
            maxRetries,
            operationName: "release",
            operation: innerCt => ReleaseStockInTransactionAsync(inventoryItemId, quantity, null, null, innerCt),
            ct);

    /// <summary>
    /// Releases previously reserved stock inside an already active caller-managed transaction
    /// without starting a nested transaction or calling <c>SaveChangesAsync</c>.
    /// </summary>
    public async Task<InventoryItemDto> ReleaseStockInTransactionAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[]? expectedRowVersion = null,
        Guid? actorId = null,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
            throw new AppException(422, "Release quantity must be greater than zero.");

        var item = await _inventoryRepo.GetByIdAsync(inventoryItemId, ct)
            ?? throw new AppException(404, $"Inventory item '{inventoryItemId}' was not found.");

        EnforceQuantityInvariants(item.QuantityTotal, item.QuantityReserved);

        byte[] rowVersion = ResolveConcurrencyToken(item.RowVersion, expectedRowVersion);

        if (item.QuantityReserved < quantity)
            throw new AppException(422,
                $"Cannot release {quantity} units — only {item.QuantityReserved} units are reserved.");

        decimal beforeReserved  = item.QuantityReserved;
        decimal beforeAvailable = item.QuantityAvailable;
        decimal afterReserved   = beforeReserved - quantity;
        decimal afterAvailable  = beforeAvailable + quantity;

        bool staged = await _inventoryRepo.TryReleaseStockAsync(inventoryItemId, quantity, rowVersion, ct);
        if (!staged)
            throw new AppException(409, $"{ConcurrencyConflictPrefix} Inventory item '{inventoryItemId}' could not release reserved stock.");

        await _auditService.RecordAsync(
            actorId, actorId.HasValue ? null : "System", null,
            "STOCK_RELEASED", "InventoryItem", inventoryItemId.ToString(),
            $"Released {quantity} reserved units back to available stock.",
            originalValue: JsonSerializer.Serialize(new { QuantityReserved = beforeReserved, QuantityAvailable = beforeAvailable }),
            newValue: JsonSerializer.Serialize(new { QuantityReserved = afterReserved, QuantityAvailable = afterAvailable }),
            ct: ct);

        await EnqueueInventoryChangedEventAsync(
            item.Id, item.ResourceTypeId, item.WarehouseId,
            item.QuantityTotal, afterReserved, afterAvailable, item.ReorderLevel,
            LogisticsEventTypes.StockReleased,
            ct);

        return await BuildUpdatedDtoAsync(item, item.QuantityTotal, afterReserved, ct);
    }

    /// <summary>
    /// Standalone concurrency-aware stock consumption with bounded retry.
    /// Decrements both <c>QuantityTotal</c> and <c>QuantityReserved</c> using <c>RowVersion</c>.
    /// </summary>
    public Task<InventoryItemDto> ConsumeStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        int maxRetries = DefaultMaxRetries,
        CancellationToken ct = default)
        => ExecuteWithConcurrencyRetryAsync(
            inventoryItemId,
            quantity,
            maxRetries,
            operationName: "consume",
            operation: innerCt => ConsumeStockInTransactionAsync(inventoryItemId, quantity, null, null, innerCt),
            ct);

    /// <summary>
    /// Consumes reserved stock inside an already active caller-managed transaction
    /// without starting a nested transaction or calling <c>SaveChangesAsync</c>.
    /// </summary>
    public async Task<InventoryItemDto> ConsumeStockInTransactionAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[]? expectedRowVersion = null,
        Guid? actorId = null,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
            throw new AppException(422, "Consumption quantity must be greater than zero.");

        var item = await _inventoryRepo.GetByIdAsync(inventoryItemId, ct)
            ?? throw new AppException(404, $"Inventory item '{inventoryItemId}' was not found.");

        EnforceQuantityInvariants(item.QuantityTotal, item.QuantityReserved);

        byte[] rowVersion = ResolveConcurrencyToken(item.RowVersion, expectedRowVersion);

        if (item.QuantityReserved < quantity)
            throw new AppException(422,
                $"Cannot consume {quantity} units — only {item.QuantityReserved} units are reserved. " +
                "Stock must be reserved before consumption.");

        if (item.QuantityTotal < quantity)
            throw new AppException(422,
                $"Cannot consume {quantity} units — only {item.QuantityTotal} total units exist.");

        decimal beforeTotal     = item.QuantityTotal;
        decimal beforeReserved  = item.QuantityReserved;
        decimal beforeAvailable = item.QuantityAvailable;
        decimal afterTotal      = beforeTotal - quantity;
        decimal afterReserved   = beforeReserved - quantity;
        decimal afterAvailable  = afterTotal - afterReserved;

        bool staged = await _inventoryRepo.TryConsumeStockAsync(inventoryItemId, quantity, rowVersion, ct);
        if (!staged)
            throw new AppException(409, $"{ConcurrencyConflictPrefix} Inventory item '{inventoryItemId}' could not consume reserved stock.");

        await _auditService.RecordAsync(
            actorId, actorId.HasValue ? null : "System", null,
            "STOCK_CONSUMED", "InventoryItem", inventoryItemId.ToString(),
            $"Consumed {quantity} reserved units upon delivery.",
            originalValue: JsonSerializer.Serialize(new
            {
                QuantityTotal     = beforeTotal,
                QuantityReserved  = beforeReserved,
                QuantityAvailable = beforeAvailable
            }),
            newValue: JsonSerializer.Serialize(new
            {
                QuantityTotal     = afterTotal,
                QuantityReserved  = afterReserved,
                QuantityAvailable = afterAvailable
            }),
            ct: ct);

        await EnqueueInventoryChangedEventAsync(
            item.Id, item.ResourceTypeId, item.WarehouseId,
            afterTotal, afterReserved, afterAvailable, item.ReorderLevel,
            LogisticsEventTypes.StockConsumed,
            ct);

        if (afterAvailable <= item.ReorderLevel)
        {
            var rt = await _resourceTypeRepo.GetByIdAsync(item.ResourceTypeId, ct);
            await EnqueueLowStockAlertEventAsync(item.Id, item.ResourceTypeId, rt?.Name, item.WarehouseId, afterAvailable, item.ReorderLevel, ct);
        }

        return await BuildUpdatedDtoAsync(item, afterTotal, afterReserved, ct);
    }

    // ================================================================
    //  Delete
    // ================================================================

    /// <summary>
    /// Permanently deletes an inventory item inside a unit-of-work transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Throws 409 Conflict if stock remains (<c>QuantityTotal &gt; 0</c>), reservations exist
    /// (<c>QuantityReserved &gt; 0</c>), any dependent allocation records reference it, or
    /// an optional <paramref name="expectedRowVersion"/> token is stale.
    /// </summary>
    public async Task DeleteAsync(
        Guid id,
        Guid actorId,
        UserRole actorRole,
        byte[]? expectedRowVersion = null,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var entity = await _inventoryRepo.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, $"Inventory item '{id}' was not found.");

            if (expectedRowVersion is { Length: > 0 })
                VerifyRowVersionMatch(entity.RowVersion, expectedRowVersion);

            if (entity.QuantityReserved > 0m)
                throw new AppException(409,
                    $"Cannot delete inventory item '{id}' — {entity.QuantityReserved} units are currently reserved.");

            if (entity.QuantityTotal > 0m)
                throw new AppException(409,
                    $"Cannot delete inventory item '{id}' while {entity.QuantityTotal} units of stock remain. Write off or adjust stock to zero first.");

            var dependentAllocations = await _allocationRepo.GetByInventoryItemIdAsync(id, innerCt);
            if (dependentAllocations.Count > 0)
            {
                int activeCount = dependentAllocations.Count(a =>
                    a.Status is AllocationStatus.Requested or AllocationStatus.Allocated or AllocationStatus.Dispatched);

                throw new AppException(409, activeCount > 0
                    ? $"Cannot delete inventory item '{id}' — {activeCount} active allocation record(s) reference it."
                    : $"Cannot delete inventory item '{id}' — {dependentAllocations.Count} dependent allocation record(s) reference it.");
            }

            string oldValues = JsonSerializer.Serialize(new
            {
                entity.ResourceTypeId,
                entity.WarehouseId,
                entity.QuantityTotal,
                entity.QuantityReserved,
                entity.ReorderLevel
            });

            await _inventoryRepo.DeleteAsync(entity, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "INVENTORY_DELETED", "InventoryItem", entity.Id.ToString(),
                $"Deleted empty inventory item '{id}'.",
                originalValue: oldValues,
                ct: innerCt);

            await EnqueueInventoryChangedEventAsync(
                entity.Id, entity.ResourceTypeId, entity.WarehouseId,
                0m, 0m, 0m, entity.ReorderLevel,
                LogisticsEventTypes.InventoryDeleted,
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    // ================================================================
    //  Concurrency, Validation, Events & Mapping Helpers
    // ================================================================

    private async Task<InventoryItemDto> ExecuteWithConcurrencyRetryAsync(
        Guid inventoryItemId,
        decimal quantity,
        int maxRetries,
        string operationName,
        Func<CancellationToken, Task<InventoryItemDto>> operation,
        CancellationToken ct)
    {
        if (quantity <= 0m)
            throw new AppException(422, $"{char.ToUpperInvariant(operationName[0])}{operationName[1..]} quantity must be greater than zero.");

        int retries = maxRetries < 1 ? DefaultMaxRetries : maxRetries;

        for (int attempt = 1; attempt <= retries; attempt++)
        {
            try
            {
                return await _uow.ExecuteInTransactionAsync(async innerCt =>
                {
                    var result = await operation(innerCt);
                    await _uow.SaveChangesAsync(innerCt);
                    return result;
                }, ct);
            }
            catch (AppException ex) when (ex.StatusCode == 409 &&
                ex.Message.StartsWith(ConcurrencyConflictPrefix, StringComparison.Ordinal))
            {
                if (attempt < retries)
                {
                    await _contextRepo.ResetTrackingAsync(ct);
                    await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), ct);
                    continue;
                }

                throw new AppException(409,
                    $"Could not {operationName} {quantity} units for inventory item '{inventoryItemId}' " +
                    $"after {retries} attempt(s) due to concurrent modification. Please retry.");
            }
        }

        throw new AppException(409,
            $"Could not {operationName} {quantity} units for inventory item '{inventoryItemId}' due to concurrent modification.");
    }

    private static byte[] ResolveConcurrencyToken(byte[] currentRowVersion, byte[]? expectedRowVersion)
    {
        if (expectedRowVersion is not null && expectedRowVersion.Length > 0)
        {
            VerifyRowVersionMatch(currentRowVersion, expectedRowVersion);
            return expectedRowVersion;
        }

        return currentRowVersion;
    }

    private static void VerifyRowVersionMatch(byte[] currentRowVersion, byte[] suppliedRowVersion)
    {
        if (currentRowVersion.Length > 0 && !currentRowVersion.AsSpan().SequenceEqual(suppliedRowVersion))
            throw new AppException(409,
                $"{ConcurrencyConflictPrefix} The inventory record has been modified by another user. Please refresh and try again.");
    }

    private static void EnforceQuantityInvariants(decimal quantityTotal, decimal quantityReserved)
    {
        if (quantityTotal < 0m)
            throw new AppException(422, $"QuantityTotal ({quantityTotal}) cannot be negative.");

        if (quantityReserved < 0m)
            throw new AppException(422, $"QuantityReserved ({quantityReserved}) cannot be negative.");

        if (quantityReserved > quantityTotal)
            throw new AppException(422,
                $"QuantityReserved ({quantityReserved}) cannot exceed QuantityTotal ({quantityTotal}).");
    }

    private static ResourceCategory? ParseCategoryFilter(InventoryFilterParams filters)
    {
        string? rawCategory = !string.IsNullOrWhiteSpace(filters.Category)
            ? filters.Category
            : filters.Type;

        if (!string.IsNullOrWhiteSpace(rawCategory) &&
            Enum.TryParse<ResourceCategory>(rawCategory.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private async Task<InventoryItemDto> MapToDtoAsync(InventoryItem item, CancellationToken ct)
    {
        var resourceType = await _resourceTypeRepo.GetByIdAsync(item.ResourceTypeId, ct);
        var warehouse    = await _warehouseRepo.GetByIdAsync(item.WarehouseId, ct);
        return MapToDto(item, resourceType, warehouse);
    }

    private async Task<InventoryItemDto> BuildUpdatedDtoAsync(
        InventoryItem item,
        decimal quantityTotal,
        decimal quantityReserved,
        CancellationToken ct)
    {
        var resourceType = await _resourceTypeRepo.GetByIdAsync(item.ResourceTypeId, ct);
        var warehouse    = await _warehouseRepo.GetByIdAsync(item.WarehouseId, ct);

        decimal quantityAvailable = quantityTotal - quantityReserved;
        bool    isLowStock        = quantityAvailable <= item.ReorderLevel;

        return new InventoryItemDto(
            Id:                item.Id,
            ResourceTypeId:    item.ResourceTypeId,
            ResourceName:      resourceType?.Name ?? item.ResourceTypeId.ToString(),
            ResourceCategory:  resourceType?.Category.ToString() ?? "Unknown",
            Unit:              resourceType?.Unit ?? string.Empty,
            IsPerishable:      resourceType?.IsPerishable ?? false,
            WarehouseId:       item.WarehouseId,
            WarehouseName:     warehouse?.Name ?? item.WarehouseId.ToString(),
            CrisisEventId:     item.CrisisEventId,
            District:          item.District,
            Province:          item.Province,
            QuantityTotal:     quantityTotal,
            QuantityReserved:  quantityReserved,
            QuantityAvailable: quantityAvailable,
            ReorderLevel:      item.ReorderLevel,
            IsLowStock:        isLowStock,
            LastRestockedUtc:  item.LastRestockedUtc,
            RowVersion:        item.RowVersion);
    }

    private static InventoryItemDto MapToDto(
        InventoryItem item,
        ResourceType? resourceType,
        Warehouse? warehouse)
    {
        string resourceName     = resourceType?.Name ?? item.ResourceTypeId.ToString();
        string resourceCategory = resourceType?.Category.ToString() ?? "Unknown";
        string unit             = resourceType?.Unit ?? string.Empty;
        bool   isPerishable     = resourceType?.IsPerishable ?? false;
        string warehouseName    = warehouse?.Name ?? item.WarehouseId.ToString();
        bool   isLowStock       = item.QuantityAvailable <= item.ReorderLevel;

        return new InventoryItemDto(
            Id:                item.Id,
            ResourceTypeId:    item.ResourceTypeId,
            ResourceName:      resourceName,
            ResourceCategory:  resourceCategory,
            Unit:              unit,
            IsPerishable:      isPerishable,
            WarehouseId:       item.WarehouseId,
            WarehouseName:     warehouseName,
            CrisisEventId:     item.CrisisEventId,
            District:          item.District,
            Province:          item.Province,
            QuantityTotal:     item.QuantityTotal,
            QuantityReserved:  item.QuantityReserved,
            QuantityAvailable: item.QuantityAvailable,
            ReorderLevel:      item.ReorderLevel,
            IsLowStock:        isLowStock,
            LastRestockedUtc:  item.LastRestockedUtc,
            RowVersion:        item.RowVersion);
    }

    private async Task<ResourceDto> MapToResourceDtoAsync(InventoryItem item, CancellationToken ct)
    {
        var resourceType = await _resourceTypeRepo.GetByIdAsync(item.ResourceTypeId, ct);
        var warehouse    = await _warehouseRepo.GetByIdAsync(item.WarehouseId, ct);

        string name      = resourceType?.Name ?? item.ResourceTypeId.ToString();
        string type      = resourceType?.Category.ToString().ToLowerInvariant() ?? "other";
        string unit      = resourceType?.Unit ?? string.Empty;
        string depotName = warehouse?.Name ?? item.WarehouseId.ToString();

        var location = warehouse is not null
            ? new GeoLocation(warehouse.Latitude, warehouse.Longitude, warehouse.AddressText, warehouse.District, warehouse.Province)
            : new GeoLocation(0m, 0m, null, item.District, item.Province);

        return new ResourceDto(
            Id:                item.Id,
            Name:              name,
            Type:              type,
            DepotId:           item.WarehouseId,
            DepotName:         depotName,
            DepotLocation:     location,
            TotalQuantity:     item.QuantityTotal,
            AllocatedQuantity: item.QuantityReserved,
            AvailableQuantity: item.QuantityAvailable,
            ReorderLevel:      item.ReorderLevel,
            Unit:              unit,
            LastRestocked:     item.LastRestockedUtc,
            CrisisEventId:     item.CrisisEventId,
            RowVersion:        item.RowVersion);
    }

    private Task EnqueueInventoryChangedEventAsync(InventoryItem item, string changeType, CancellationToken ct)
        => EnqueueInventoryChangedEventAsync(
            item.Id, item.ResourceTypeId, item.WarehouseId,
            item.QuantityTotal, item.QuantityReserved, item.QuantityAvailable,
            item.ReorderLevel, changeType, ct);

    private async Task EnqueueInventoryChangedEventAsync(
        Guid itemId,
        Guid resourceTypeId,
        Guid warehouseId,
        decimal totalQuantity,
        decimal reservedQuantity,
        decimal availableQuantity,
        decimal reorderLevel,
        string changeType,
        CancellationToken ct)
    {
        var payload = new InventoryChangedEventPayload(
            ResourceId:       itemId,
            ResourceTypeId:   resourceTypeId,
            WarehouseId:      warehouseId,
            TotalQuantity:    totalQuantity,
            ReservedQuantity: reservedQuantity,
            Available:        availableQuantity,
            LowStock:         availableQuantity <= reorderLevel,
            ChangeType:       changeType,
            OccurredAtUtc:    DateTime.UtcNow);

        await _outbox.EnqueueAsync(
            LogisticsEventTypes.InventoryChanged,
            payload,
            $"inv-chg:{itemId}:{Guid.NewGuid():N}",
            ct);
    }

    private Task EnqueueLowStockAlertEventAsync(InventoryItem item, string? resourceName, CancellationToken ct)
        => EnqueueLowStockAlertEventAsync(
            item.Id, item.ResourceTypeId, resourceName, item.WarehouseId,
            item.QuantityAvailable, item.ReorderLevel, ct);

    private async Task EnqueueLowStockAlertEventAsync(
        Guid itemId,
        Guid resourceTypeId,
        string? resourceName,
        Guid warehouseId,
        decimal availableQuantity,
        decimal reorderLevel,
        CancellationToken ct)
    {
        var payload = new LowStockAlertEventPayload(
            InventoryItemId:   itemId,
            ResourceTypeId:    resourceTypeId,
            ResourceName:      resourceName,
            WarehouseId:       warehouseId,
            AvailableQuantity: availableQuantity,
            ReorderLevel:      reorderLevel,
            DetectedAtUtc:     DateTime.UtcNow);

        await _outbox.EnqueueAsync(
            LogisticsEventTypes.LowStockAlert,
            payload,
            $"lowstock:{itemId}:{Guid.NewGuid():N}",
            ct);
    }
}
