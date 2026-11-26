using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Logistics;

// ============================================================
//  Module C Domain Event Types & Payloads (Logistics)
// ============================================================

/// <summary>Logistics module domain event type constants (Observer pattern).</summary>
public static class LogisticsEventTypes
{
    public const string ResourceTypeCreated  = "ResourceTypeCreated";
    public const string ResourceTypeUpdated  = "ResourceTypeUpdated";
    public const string ResourceTypeDeleted  = "ResourceTypeDeleted";
    public const string WarehouseCreated     = "WarehouseCreated";
    public const string WarehouseUpdated     = "WarehouseUpdated";
    public const string WarehouseDeactivated = "WarehouseDeactivated";
    public const string InventoryCreated     = "InventoryCreated";
    public const string InventoryUpdated     = "InventoryUpdated";
    public const string InventoryDeleted     = "InventoryDeleted";
    public const string InventoryChanged     = "InventoryChanged";
    public const string StockAdjusted        = "StockAdjusted";
    public const string StockReserved        = "StockReserved";
    public const string StockReleased        = "StockReleased";
    public const string StockConsumed        = "StockConsumed";
    public const string LowStockAlert        = "LowStockAlert";
}

/// <summary>
/// Standardized domain event payload preserving inventory state changes for
/// real-time SignalR broadcasts (<c>InventoryChanged</c>) via <see cref="IOutbox"/>.
/// </summary>
public record InventoryChangedEventPayload(
    Guid ResourceId,
    Guid ResourceTypeId,
    Guid WarehouseId,
    decimal TotalQuantity,
    decimal ReservedQuantity,
    decimal Available,
    bool LowStock,
    string ChangeType,
    DateTime OccurredAtUtc);

/// <summary>
/// Standardized replenishment alert payload emitted when available stock
/// reaches or drops below <c>ReorderLevel</c>.
/// </summary>
public record LowStockAlertEventPayload(
    Guid InventoryItemId,
    Guid ResourceTypeId,
    string? ResourceName,
    Guid WarehouseId,
    decimal AvailableQuantity,
    decimal ReorderLevel,
    DateTime DetectedAtUtc);

// ============================================================
//  Phase 3.3 – ResourceTypeService
// ============================================================

/// <summary>
/// Repository + Observer pattern: Application service managing the resource type catalogue.
/// Enforces duplicate prevention, safe deletion, role validation aligned with <c>ManageLogistics</c>,
/// paginated/sorted querying, and delegates persistence through repository, <see cref="IUnitOfWork"/>,
/// <see cref="IAuditService"/>, and <see cref="IOutbox"/> abstractions.
/// </summary>
public class ResourceTypeService : IResourceTypeService
{
    private readonly IResourceTypeRepository _resourceTypeRepo;
    private readonly IInventoryRepository    _inventoryRepo;
    private readonly IUserRepository         _userRepo;
    private readonly IUnitOfWork             _uow;
    private readonly IAuditService           _auditService;
    private readonly IOutbox                 _outbox;

    /// <summary>Initialises the ResourceTypeService with all required dependencies.</summary>
    public ResourceTypeService(
        IResourceTypeRepository resourceTypeRepo,
        IInventoryRepository    inventoryRepo,
        IUserRepository         userRepo,
        IUnitOfWork             uow,
        IAuditService           auditService,
        IOutbox                 outbox)
    {
        _resourceTypeRepo = resourceTypeRepo;
        _inventoryRepo    = inventoryRepo;
        _userRepo         = userRepo;
        _uow              = uow;
        _auditService     = auditService;
        _outbox           = outbox;
    }

    // ----------------------------------------------------------------
    //  List (paginated, filtered, sorted)
    // ----------------------------------------------------------------

    /// <summary>
    /// Returns a paginated, filtered, and sorted list of resource types.
    /// </summary>
    public async Task<PagedResult<ResourceTypeDto>> ListAsync(
        ResourceTypeFilterParams filters,
        CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(filters.Page, filters.PageSize);

        var (items, total) = await _resourceTypeRepo.ListAsync(
            category:       filters.Category,
            isPerishable:   filters.IsPerishable,
            search:         filters.Search?.Trim(),
            page:           page,
            pageSize:       pageSize,
            sortBy:         filters.SortBy,
            sortDescending: filters.SortDescending,
            ct:             ct);

        var dtos = items.Select(MapToDto).ToList().AsReadOnly();
        return new PagedResult<ResourceTypeDto>(dtos, total, page, pageSize);
    }

    // ----------------------------------------------------------------
    //  Get by ID
    // ----------------------------------------------------------------

    /// <summary>Returns a resource type by identifier. Throws 404 when not found.</summary>
    public async Task<ResourceTypeDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var rt = await _resourceTypeRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, $"Resource type '{id}' was not found.");

        return MapToDto(rt);
    }

    // ----------------------------------------------------------------
    //  Create
    // ----------------------------------------------------------------

    /// <summary>
    /// Creates a new resource type inside a unit-of-work transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Throws 403 for unauthorized roles, 422 for invalid fields, 409 if name already exists.
    /// </summary>
    public async Task<ResourceTypeDto> CreateAsync(
        CreateResourceTypeRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        ValidateResourceTypeFields(request.Name, request.Category, request.Unit);

        string trimmedName = request.Name.Trim();
        string trimmedUnit = request.Unit.Trim();

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var existing = await _resourceTypeRepo.GetByNameAsync(trimmedName, innerCt);
            if (existing is not null)
                throw new AppException(409, $"A resource type named '{trimmedName}' already exists.");

            var entity = new ResourceType
            {
                Id           = Guid.NewGuid(),
                Name         = trimmedName,
                Category     = request.Category,
                Unit         = trimmedUnit,
                IsPerishable = request.IsPerishable,
            };

            await _resourceTypeRepo.AddAsync(entity, innerCt);

            var dto = MapToDto(entity);
            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "RESOURCE_TYPE_CREATED", "ResourceType", entity.Id.ToString(),
                $"Created resource type '{entity.Name}' [{entity.Category}/{entity.Unit}]",
                newValue: JsonSerializer.Serialize(dto),
                ct: innerCt);

            await _outbox.EnqueueAsync(
                LogisticsEventTypes.ResourceTypeCreated,
                dto,
                $"rt-created:{entity.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return dto;
        }, ct);
    }

    // ----------------------------------------------------------------
    //  Update
    // ----------------------------------------------------------------

    /// <summary>
    /// Updates an existing resource type inside a unit-of-work transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Throws 404 if not found, 422 for invalid fields, 409 if the new name collides with another type.
    /// </summary>
    public async Task<ResourceTypeDto> UpdateAsync(
        Guid id,
        UpdateResourceTypeRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        ValidateResourceTypeFields(request.Name, request.Category, request.Unit);

        string trimmedName = request.Name.Trim();
        string trimmedUnit = request.Unit.Trim();

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var entity = await _resourceTypeRepo.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, $"Resource type '{id}' was not found.");

            var nameConflict = await _resourceTypeRepo.GetByNameAsync(trimmedName, innerCt);
            if (nameConflict is not null && nameConflict.Id != id)
                throw new AppException(409, $"A resource type named '{trimmedName}' already exists.");

            string oldValues = JsonSerializer.Serialize(MapToDto(entity));

            entity.Name         = trimmedName;
            entity.Category     = request.Category;
            entity.Unit         = trimmedUnit;
            entity.IsPerishable = request.IsPerishable;

            await _resourceTypeRepo.UpdateAsync(entity, innerCt);

            var dto = MapToDto(entity);
            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "RESOURCE_TYPE_UPDATED", "ResourceType", entity.Id.ToString(),
                $"Updated resource type '{entity.Name}'",
                originalValue: oldValues,
                newValue: JsonSerializer.Serialize(dto),
                ct: innerCt);

            await _outbox.EnqueueAsync(
                LogisticsEventTypes.ResourceTypeUpdated,
                dto,
                $"rt-updated:{entity.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return dto;
        }, ct);
    }

    // ----------------------------------------------------------------
    //  Delete
    // ----------------------------------------------------------------

    /// <summary>
    /// Deletes a resource type inside a unit-of-work transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Throws 409 Conflict if any inventory record references this resource type.
    /// </summary>
    public async Task DeleteAsync(
        Guid id,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var entity = await _resourceTypeRepo.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, $"Resource type '{id}' was not found.");

            var (_, inventoryRefCount) = await _inventoryRepo.ListAsync(
                crisisEventId:  null,
                warehouseId:    null,
                resourceTypeId: id,
                category:       null,
                lowStock:       null,
                search:         null,
                page:           1,
                pageSize:       1,
                sortBy:         null,
                sortDescending: false,
                ct:             innerCt);

            if (inventoryRefCount > 0)
                throw new AppException(409,
                    $"Cannot delete resource type '{entity.Name}' — {inventoryRefCount} inventory record(s) still reference it.");

            string oldValues = JsonSerializer.Serialize(MapToDto(entity));
            await _resourceTypeRepo.DeleteAsync(entity, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "RESOURCE_TYPE_DELETED", "ResourceType", entity.Id.ToString(),
                $"Deleted resource type '{entity.Name}'",
                originalValue: oldValues,
                ct: innerCt);

            await _outbox.EnqueueAsync(
                LogisticsEventTypes.ResourceTypeDeleted,
                new { entity.Id, entity.Name, entity.Category, entity.Unit, DeletedAtUtc = DateTime.UtcNow },
                $"rt-deleted:{entity.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    // ----------------------------------------------------------------
    //  Helpers & Mapping
    // ----------------------------------------------------------------

    private static void ValidateResourceTypeFields(string? name, ResourceCategory category, string? unit)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new AppException(422, "Resource type name is required.");

        if (name.Trim().Length > 100)
            throw new AppException(422, "Resource type name cannot exceed 100 characters.");

        if (string.IsNullOrWhiteSpace(unit))
            throw new AppException(422, "Measurement unit is required.");

        if (unit.Trim().Length > 20)
            throw new AppException(422, "Measurement unit cannot exceed 20 characters.");

        if (!Enum.IsDefined(category))
            throw new AppException(422, $"Invalid resource category '{category}'.");
    }

    private static ResourceTypeDto MapToDto(ResourceType rt) =>
        new(rt.Id, rt.Name, rt.Category, rt.Unit, rt.IsPerishable);
}

// ============================================================
//  Phase 3.3 – WarehouseService
// ============================================================

/// <summary>
/// Repository + Observer pattern: Application service managing warehouses and relief depots.
/// Validates OrganisationId and CrisisEventId via <see cref="ILogisticsContextRepository"/>,
/// enforces authorization aligned with <c>ManageLogistics</c>, supports district and province
/// filtering, unpaginated stock/item aggregation, Outbox event publishing, and safe deactivation.
/// </summary>
public class WarehouseService : IWarehouseService
{
    private readonly IWarehouseRepository          _warehouseRepo;
    private readonly IInventoryRepository          _inventoryRepo;
    private readonly IResourceAllocationRepository _allocationRepo;
    private readonly ILogisticsContextRepository   _contextRepo;
    private readonly IUserRepository               _userRepo;
    private readonly IUnitOfWork                   _uow;
    private readonly IAuditService                 _auditService;
    private readonly IOutbox                       _outbox;

    /// <summary>Initialises the WarehouseService with all required dependencies.</summary>
    public WarehouseService(
        IWarehouseRepository          warehouseRepo,
        IInventoryRepository          inventoryRepo,
        IResourceAllocationRepository allocationRepo,
        ILogisticsContextRepository   contextRepo,
        IUserRepository               userRepo,
        IUnitOfWork                   uow,
        IAuditService                 auditService,
        IOutbox                       outbox)
    {
        _warehouseRepo  = warehouseRepo;
        _inventoryRepo  = inventoryRepo;
        _allocationRepo = allocationRepo;
        _contextRepo    = contextRepo;
        _userRepo       = userRepo;
        _uow            = uow;
        _auditService   = auditService;
        _outbox         = outbox;
    }

    // ----------------------------------------------------------------
    //  List
    // ----------------------------------------------------------------

    /// <summary>
    /// Returns a paginated, filtered, sorted warehouse list including District and Province filters
    /// and unpaginated per-warehouse inventory aggregates.
    /// </summary>
    public async Task<PagedResult<WarehouseDto>> ListAsync(
        WarehouseFilterParams filters,
        CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(filters.Page, filters.PageSize);

        var (items, total) = await _warehouseRepo.ListAsync(
            crisisEventId:  filters.CrisisEventId,
            organisationId: filters.OrganisationId,
            district:       filters.District?.Trim(),
            province:       filters.Province?.Trim(),
            search:         filters.Search?.Trim(),
            isActive:       filters.IsActive,
            page:           page,
            pageSize:       pageSize,
            sortBy:         filters.SortBy,
            sortDescending: filters.SortDescending,
            ct:             ct);

        if (items.Count == 0)
            return new PagedResult<WarehouseDto>(Array.Empty<WarehouseDto>(), total, page, pageSize);

        // Fetch unpaginated stock/item aggregates for all page items in one repository call
        var warehouseIds = items.Select(w => w.Id).ToList();
        var aggregates   = await _inventoryRepo.GetWarehouseAggregatesAsync(warehouseIds, null, ct);

        // Resolve distinct Organisation names once per unique OrganisationId on the page
        var orgNames = new Dictionary<Guid, string?>();
        foreach (var orgId in items.Select(w => w.OrganisationId).Distinct())
        {
            var org = await _contextRepo.GetOrganisationByIdAsync(orgId, ct);
            orgNames[orgId] = org?.Name;
        }

        var dtos = items.Select(w =>
        {
            aggregates.TryGetValue(w.Id, out var agg);
            orgNames.TryGetValue(w.OrganisationId, out var orgName);
            return BuildWarehouseDto(w, orgName, agg.TotalItems, agg.TotalQuantity);
        }).ToList().AsReadOnly();

        return new PagedResult<WarehouseDto>(dtos, total, page, pageSize);
    }

    // ----------------------------------------------------------------
    //  Get by ID
    // ----------------------------------------------------------------

    /// <summary>Returns a warehouse by identifier with unpaginated stock aggregates. Throws 404 when not found.</summary>
    public async Task<WarehouseDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var warehouse = await _warehouseRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, $"Warehouse '{id}' was not found.");

        return await MapSingleToDtoAsync(warehouse, null, ct);
    }

    // ----------------------------------------------------------------
    //  Get active depots
    // ----------------------------------------------------------------

    /// <summary>
    /// Returns lightweight <see cref="ResourceDepotDto"/> summaries for all active depots,
    /// with unpaginated item counts computed across the crisis scope.
    /// </summary>
    public async Task<IReadOnlyList<ResourceDepotDto>> GetActiveDepotsAsync(
        Guid? crisisEventId,
        CancellationToken ct = default)
    {
        var depots = await _warehouseRepo.GetActiveDepotsAsync(crisisEventId, ct);
        if (depots.Count == 0)
            return Array.Empty<ResourceDepotDto>();

        var depotIds   = depots.Select(d => d.Id).ToList();
        var aggregates = await _inventoryRepo.GetWarehouseAggregatesAsync(depotIds, crisisEventId, ct);

        return depots.Select(d =>
        {
            aggregates.TryGetValue(d.Id, out var agg);
            return new ResourceDepotDto(
                Id:            d.Id,
                Name:          d.Name,
                Location:      new GeoLocation(d.Latitude, d.Longitude, d.AddressText, d.District, d.Province),
                CrisisEventId: d.CrisisEventId,
                TotalItems:    agg.TotalItems);
        }).ToList().AsReadOnly();
    }

    // ----------------------------------------------------------------
    //  Create
    // ----------------------------------------------------------------

    /// <summary>
    /// Creates a new warehouse or relief depot inside a unit-of-work transaction.
    /// Validates actor role (<c>ManageLogistics</c>), OrganisationId, optional CrisisEventId,
    /// geospatial coordinates, and organisation-scoped duplicate depot names.
    /// </summary>
    public async Task<WarehouseDto> CreateAsync(
        CreateWarehouseRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (request.OrganisationId == Guid.Empty)
            throw new AppException(422, "A valid OrganisationId is required.");

        if (request.CrisisEventId == Guid.Empty)
            throw new AppException(422, "CrisisEventId cannot be an empty GUID when provided.");

        ValidateWarehouseFields(
            request.Name, request.AddressText, request.District,
            request.Province, request.Latitude, request.Longitude);

        string trimmedName = request.Name.Trim();

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var org = await _contextRepo.GetOrganisationByIdAsync(request.OrganisationId, innerCt)
                ?? throw new AppException(404, $"Organisation '{request.OrganisationId}' was not found.");

            if (request.CrisisEventId.HasValue)
            {
                _ = await _contextRepo.GetCrisisEventByIdAsync(request.CrisisEventId.Value, innerCt)
                    ?? throw new AppException(404, $"Crisis event '{request.CrisisEventId.Value}' was not found.");
            }

            var (existingOrgWarehouses, _) = await _warehouseRepo.ListAsync(
                crisisEventId:  null,
                organisationId: request.OrganisationId,
                district:       null,
                province:       null,
                search:         trimmedName,
                isActive:       null,
                page:           1,
                pageSize:       50,
                sortBy:         null,
                sortDescending: false,
                ct:             innerCt);

            if (existingOrgWarehouses.Any(w => string.Equals(w.Name, trimmedName, StringComparison.OrdinalIgnoreCase)))
                throw new AppException(409,
                    $"A warehouse named '{trimmedName}' already exists for organisation '{org.Name}'.");

            var entity = new Warehouse
            {
                Id             = Guid.NewGuid(),
                Name           = trimmedName,
                OrganisationId = org.Id,
                CrisisEventId  = request.CrisisEventId,
                AddressText    = request.AddressText.Trim(),
                District       = request.District?.Trim(),
                Province       = request.Province?.Trim(),
                Latitude       = request.Latitude,
                Longitude      = request.Longitude,
                IsActive       = request.IsActive,
            };

            await _warehouseRepo.AddAsync(entity, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "WAREHOUSE_CREATED", "Warehouse", entity.Id.ToString(),
                $"Created warehouse '{entity.Name}' for '{org.Name}' in {entity.District ?? "unspecified district"}",
                newValue: JsonSerializer.Serialize(MapToSimpleSnapshot(entity)),
                ct: innerCt);

            await _outbox.EnqueueAsync(
                LogisticsEventTypes.WarehouseCreated,
                MapToSimpleSnapshot(entity),
                $"wh-created:{entity.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return BuildWarehouseDto(entity, org.Name, totalItems: 0, totalStockQuantity: 0m);
        }, ct);
    }

    // ----------------------------------------------------------------
    //  Update
    // ----------------------------------------------------------------

    /// <summary>
    /// Updates an existing warehouse inside a unit-of-work transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Throws 404 if warehouse or referenced CrisisEventId is not found, 422 for invalid fields,
    /// 409 for duplicate org-scoped names or unsafe deactivation.
    /// </summary>
    public async Task<WarehouseDto> UpdateAsync(
        Guid id,
        UpdateWarehouseRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (request.CrisisEventId == Guid.Empty)
            throw new AppException(422, "CrisisEventId cannot be an empty GUID when provided.");

        ValidateWarehouseFields(
            request.Name, request.AddressText, request.District,
            request.Province, request.Latitude, request.Longitude);

        string trimmedName = request.Name.Trim();

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var entity = await _warehouseRepo.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, $"Warehouse '{id}' was not found.");

            if (request.CrisisEventId.HasValue)
            {
                _ = await _contextRepo.GetCrisisEventByIdAsync(request.CrisisEventId.Value, innerCt)
                    ?? throw new AppException(404, $"Crisis event '{request.CrisisEventId.Value}' was not found.");
            }

            var (existingOrgWarehouses, _) = await _warehouseRepo.ListAsync(
                crisisEventId:  null,
                organisationId: entity.OrganisationId,
                district:       null,
                province:       null,
                search:         trimmedName,
                isActive:       null,
                page:           1,
                pageSize:       50,
                sortBy:         null,
                sortDescending: false,
                ct:             innerCt);

            if (existingOrgWarehouses.Any(w => w.Id != id &&
                    string.Equals(w.Name, trimmedName, StringComparison.OrdinalIgnoreCase)))
            {
                throw new AppException(409,
                    $"Another warehouse named '{trimmedName}' already exists for this organisation.");
            }

            if (entity.IsActive && !request.IsActive)
            {
                await EnsureSafeToDeactivateAsync(entity, innerCt);
            }

            string oldValues = JsonSerializer.Serialize(MapToSimpleSnapshot(entity));

            entity.Name          = trimmedName;
            entity.CrisisEventId = request.CrisisEventId;
            entity.AddressText   = request.AddressText.Trim();
            entity.District      = request.District?.Trim();
            entity.Province      = request.Province?.Trim();
            entity.Latitude      = request.Latitude;
            entity.Longitude     = request.Longitude;
            entity.IsActive      = request.IsActive;

            await _warehouseRepo.UpdateAsync(entity, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "WAREHOUSE_UPDATED", "Warehouse", entity.Id.ToString(),
                $"Updated warehouse '{entity.Name}'",
                originalValue: oldValues,
                newValue: JsonSerializer.Serialize(MapToSimpleSnapshot(entity)),
                ct: innerCt);

            await _outbox.EnqueueAsync(
                LogisticsEventTypes.WarehouseUpdated,
                MapToSimpleSnapshot(entity),
                $"wh-updated:{entity.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return await MapSingleToDtoAsync(entity, null, innerCt);
        }, ct);
    }

    // ----------------------------------------------------------------
    //  Deactivate (soft delete)
    // ----------------------------------------------------------------

    /// <summary>
    /// Soft-deactivates a warehouse by setting <c>IsActive = false</c> inside a transaction.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager or EmergencyCoordinator).
    /// Throws 409 if the warehouse has active reservations, remaining stock, or active allocations.
    /// </summary>
    public async Task DeactivateAsync(
        Guid id,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var entity = await _warehouseRepo.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, $"Warehouse '{id}' was not found.");

            if (!entity.IsActive)
                throw new AppException(409, $"Warehouse '{entity.Name}' is already inactive.");

            await EnsureSafeToDeactivateAsync(entity, innerCt);

            entity.IsActive = false;

            await _warehouseRepo.UpdateAsync(entity, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "WAREHOUSE_DEACTIVATED", "Warehouse", entity.Id.ToString(),
                $"Deactivated warehouse '{entity.Name}'",
                originalValue: "IsActive=true",
                newValue: "IsActive=false",
                ct: innerCt);

            await _outbox.EnqueueAsync(
                LogisticsEventTypes.WarehouseDeactivated,
                new { entity.Id, entity.Name, entity.District, entity.Province, DeactivatedAtUtc = DateTime.UtcNow },
                $"wh-deactivated:{entity.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    // ----------------------------------------------------------------
    //  Validation & Safety Helpers
    // ----------------------------------------------------------------

    private async Task EnsureSafeToDeactivateAsync(Warehouse entity, CancellationToken ct)
    {
        int activeAllocations = await _allocationRepo.GetActiveAllocationsCountAsync(entity.Id, ct);
        if (activeAllocations > 0)
            throw new AppException(409,
                $"Cannot deactivate warehouse '{entity.Name}' — {activeAllocations} active allocation(s) reference it.");

        var (totalItems, totalQty, reservedQty) = await _inventoryRepo.GetWarehouseAggregateAsync(entity.Id, null, ct);

        if (reservedQty > 0m)
            throw new AppException(409,
                $"Cannot deactivate warehouse '{entity.Name}' — {reservedQty:0.##} reserved units remain in inventory.");

        if (totalQty > 0m)
            throw new AppException(409,
                $"Cannot deactivate warehouse '{entity.Name}' — {totalQty:0.##} units of stock remain across {totalItems} inventory item(s). Transfer or write off stock first.");
    }

    private static void ValidateWarehouseFields(
        string? name,
        string? addressText,
        string? district,
        string? province,
        decimal latitude,
        decimal longitude)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new AppException(422, "Warehouse name is required.");

        if (name.Trim().Length > 200)
            throw new AppException(422, "Warehouse name cannot exceed 200 characters.");

        if (string.IsNullOrWhiteSpace(addressText))
            throw new AppException(422, "Warehouse address is required.");

        if (addressText.Trim().Length > 500)
            throw new AppException(422, "Warehouse address cannot exceed 500 characters.");

        if (district is not null && district.Trim().Length > 100)
            throw new AppException(422, "District cannot exceed 100 characters.");

        if (province is not null && province.Trim().Length > 100)
            throw new AppException(422, "Province cannot exceed 100 characters.");

        if (latitude is < -90m or > 90m)
            throw new AppException(422, $"Latitude ({latitude}) must be between -90 and 90.");

        if (longitude is < -180m or > 180m)
            throw new AppException(422, $"Longitude ({longitude}) must be between -180 and 180.");
    }

    // ----------------------------------------------------------------
    //  Mapping
    // ----------------------------------------------------------------

    private async Task<WarehouseDto> MapSingleToDtoAsync(Warehouse w, string? preloadedOrgName, CancellationToken ct)
    {
        var (totalItems, totalQty, _) = await _inventoryRepo.GetWarehouseAggregateAsync(w.Id, null, ct);
        string? orgName = preloadedOrgName
            ?? (await _contextRepo.GetOrganisationByIdAsync(w.OrganisationId, ct))?.Name;

        return BuildWarehouseDto(w, orgName, totalItems, totalQty);
    }

    private static WarehouseDto BuildWarehouseDto(
        Warehouse w,
        string? organisationName,
        int totalItems,
        decimal totalStockQuantity) =>
        new(
            Id:                 w.Id,
            Name:               w.Name,
            OrganisationId:     w.OrganisationId,
            OrganisationName:   organisationName,
            CrisisEventId:      w.CrisisEventId,
            AddressText:        w.AddressText,
            District:           w.District,
            Province:           w.Province,
            Latitude:           w.Latitude,
            Longitude:          w.Longitude,
            Location:           new GeoLocation(w.Latitude, w.Longitude, w.AddressText, w.District, w.Province),
            IsActive:           w.IsActive,
            TotalItems:         totalItems,
            TotalStockQuantity: totalStockQuantity);

    private static object MapToSimpleSnapshot(Warehouse w) => new
    {
        w.Id, w.Name, w.AddressText, w.District, w.Province,
        w.Latitude, w.Longitude, w.IsActive, w.CrisisEventId
    };
}
