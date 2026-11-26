using Microsoft.EntityFrameworkCore;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Repositories;

// ============================================================
//  Module C: Cross-Module Context & Concurrency Helper Repository
// ============================================================

/// <summary>
/// EF Core implementation of <see cref="ILogisticsContextRepository"/> providing
/// cross-module lookups, atomic recommendation claim updates, and transaction-scoped
/// demand serialization locks without polluting other modules' contracts.
/// </summary>
public class LogisticsContextRepository : ILogisticsContextRepository
{
    private readonly AppDbContext _db;

    public LogisticsContextRepository(AppDbContext db) => _db = db;

    public async Task<Organisation?> GetOrganisationByIdAsync(Guid organisationId, CancellationToken ct = default)
        => await _db.Organisations.FirstOrDefaultAsync(x => x.Id == organisationId, ct);

    public async Task<CrisisEvent?> GetCrisisEventByIdAsync(Guid crisisEventId, CancellationToken ct = default)
        => await _db.CrisisEvents.FirstOrDefaultAsync(x => x.Id == crisisEventId, ct);

    public async Task<HouseholdProfile?> GetHouseholdProfileByIdAsync(Guid householdProfileId, CancellationToken ct = default)
        => await _db.HouseholdProfiles.FirstOrDefaultAsync(x => x.Id == householdProfileId, ct);

    public async Task<bool> HasPendingResourceRecommendationAsync(Guid requestId, CancellationToken ct = default)
        => await _db.AiRecommendations.AnyAsync(
            r => r.RequestId == requestId
              && r.Type == AiRecommendationType.ResourceMatch
              && r.Status == RecommendationStatus.Pending,
            ct);

    public async Task<List<AiRecommendation>> GetPendingResourceMatchRecommendationsAsync(CancellationToken ct = default)
        => await _db.AiRecommendations
            .AsNoTracking()
            .Where(r => r.Type == AiRecommendationType.ResourceMatch && r.Status == RecommendationStatus.Pending)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task<List<AiRecommendation>> GetActiveResourceMatchRecommendationsAsync(CancellationToken ct = default)
        => await _db.AiRecommendations
            .AsNoTracking()
            .Where(r => r.Type == AiRecommendationType.ResourceMatch
                     && (r.Status == RecommendationStatus.Pending
                      || r.Status == RecommendationStatus.Approved
                      || r.Status == RecommendationStatus.Modified))
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task<bool> TryClaimPendingRecommendationAsync(
        Guid recommendationId,
        RecommendationStatus targetStatus,
        CancellationToken ct = default)
    {
        if (_db.Database.IsRelational())
        {
            int affected = await _db.AiRecommendations
                .Where(r => r.Id == recommendationId && r.Status == RecommendationStatus.Pending)
                .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.Status, targetStatus), ct);

            if (affected == 0)
                return false;

            var tracked = _db.AiRecommendations.Local.FirstOrDefault(r => r.Id == recommendationId);
            if (tracked is not null)
            {
                tracked.Status = targetStatus;
                var statusEntry = _db.Entry(tracked).Property(r => r.Status);
                statusEntry.OriginalValue = targetStatus;
                statusEntry.IsModified    = false;
            }

            return true;
        }

        var entity = await _db.AiRecommendations.FirstOrDefaultAsync(r => r.Id == recommendationId, ct);
        if (entity is null || entity.Status != RecommendationStatus.Pending)
            return false;

        entity.Status = targetStatus;
        return true;
    }

    public async Task LockRequestForAllocationAsync(Guid requestId, CancellationToken ct = default)
    {
        if (_db.Database.IsSqlServer())
        {
            // Serializes concurrent multi-warehouse allocations targeting the same AssistanceRequestId
            // inside SQL Server ReadCommitted transactions without mutating request columns unnecessarily.
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT [Id] FROM [AssistanceRequests] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {requestId}",
                ct);
        }
    }

    public async Task LockAllocationForDispatchAsync(Guid allocationId, CancellationToken ct = default)
    {
        if (_db.Database.IsSqlServer())
        {
            // Serializes concurrent dispatch scheduling and dispatch transitions targeting the same allocation.
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT [Id] FROM [ResourceAllocations] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {allocationId}",
                ct);
        }
    }

    public Task ResetTrackingAsync(CancellationToken ct = default)
    {
        _db.ChangeTracker.Clear();
        return Task.CompletedTask;
    }
}

// ============================================================
//  Module C: ResourceType Repository
// ============================================================

/// <summary>EF Core implementation of <see cref="IResourceTypeRepository"/>.</summary>
public class ResourceTypeRepository : IResourceTypeRepository
{
    private readonly AppDbContext _db;

    public ResourceTypeRepository(AppDbContext db) => _db = db;

    public async Task<ResourceType?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.ResourceTypes.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<ResourceType?> GetByNameAsync(string name, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        string normalized = name.Trim().ToLower();
        return await _db.ResourceTypes.FirstOrDefaultAsync(
            x => x.Name.ToLower() == normalized,
            ct);
    }

    public async Task<(List<ResourceType> Items, int TotalCount)> ListAsync(
        ResourceCategory? category = null,
        bool? isPerishable = null,
        string? search = null,
        int page = 1,
        int pageSize = 50,
        string? sortBy = null,
        bool sortDescending = false,
        CancellationToken ct = default)
    {
        var q = _db.ResourceTypes.AsNoTracking().AsQueryable();

        if (category.HasValue)
            q = q.Where(x => x.Category == category.Value);

        if (isPerishable.HasValue)
            q = q.Where(x => x.IsPerishable == isPerishable.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            q = q.Where(x => x.Name.Contains(term) || x.Unit.Contains(term));
        }

        int totalCount = await q.CountAsync(ct);

        q = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("category", true)      => q.OrderByDescending(x => x.Category).ThenBy(x => x.Name),
            ("category", false)     => q.OrderBy(x => x.Category).ThenBy(x => x.Name),
            ("unit", true)          => q.OrderByDescending(x => x.Unit).ThenBy(x => x.Name),
            ("unit", false)         => q.OrderBy(x => x.Unit).ThenBy(x => x.Name),
            ("isperishable", true)  => q.OrderByDescending(x => x.IsPerishable).ThenBy(x => x.Name),
            ("isperishable", false) => q.OrderBy(x => x.IsPerishable).ThenBy(x => x.Name),
            (_, true)               => q.OrderByDescending(x => x.Name),
            _                       => q.OrderBy(x => x.Name),
        };

        int skip = Math.Max(0, (page - 1) * pageSize);
        var items = await q.Skip(skip).Take(pageSize).ToListAsync(ct);
        return (items, totalCount);
    }

    public async Task AddAsync(ResourceType resourceType, CancellationToken ct = default)
        => await _db.ResourceTypes.AddAsync(resourceType, ct);

    public Task UpdateAsync(ResourceType resourceType, CancellationToken ct = default)
    {
        _db.ResourceTypes.Update(resourceType);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(ResourceType resourceType, CancellationToken ct = default)
    {
        _db.ResourceTypes.Remove(resourceType);
        return Task.CompletedTask;
    }

    public async Task<bool> ExistsAsync(Guid id, CancellationToken ct = default)
        => await _db.ResourceTypes.AnyAsync(x => x.Id == id, ct);
}

// ============================================================
//  Module C: Warehouse Repository
// ============================================================

/// <summary>EF Core implementation of <see cref="IWarehouseRepository"/>.</summary>
public class WarehouseRepository : IWarehouseRepository
{
    private readonly AppDbContext _db;

    public WarehouseRepository(AppDbContext db) => _db = db;

    public async Task<Warehouse?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.Warehouses.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<(List<Warehouse> Items, int TotalCount)> ListAsync(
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
        CancellationToken ct = default)
    {
        var q = _db.Warehouses.AsNoTracking().AsQueryable();

        if (crisisEventId.HasValue)
            q = q.Where(x => x.CrisisEventId == crisisEventId.Value);

        if (organisationId.HasValue)
            q = q.Where(x => x.OrganisationId == organisationId.Value);

        if (!string.IsNullOrWhiteSpace(district))
        {
            string normalizedDistrict = district.Trim().ToLower();
            q = q.Where(x => x.District != null && x.District.ToLower() == normalizedDistrict);
        }

        if (!string.IsNullOrWhiteSpace(province))
        {
            string normalizedProvince = province.Trim().ToLower();
            q = q.Where(x => x.Province != null && x.Province.ToLower() == normalizedProvince);
        }

        if (isActive.HasValue)
            q = q.Where(x => x.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            q = q.Where(x =>
                x.Name.Contains(term) ||
                x.AddressText.Contains(term) ||
                (x.District != null && x.District.Contains(term)) ||
                (x.Province != null && x.Province.Contains(term)));
        }

        int totalCount = await q.CountAsync(ct);

        q = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("district", true)  => q.OrderByDescending(x => x.District ?? string.Empty).ThenBy(x => x.Name),
            ("district", false) => q.OrderBy(x => x.District ?? string.Empty).ThenBy(x => x.Name),
            ("province", true)  => q.OrderByDescending(x => x.Province ?? string.Empty).ThenBy(x => x.Name),
            ("province", false) => q.OrderBy(x => x.Province ?? string.Empty).ThenBy(x => x.Name),
            ("isactive", true)  => q.OrderByDescending(x => x.IsActive).ThenBy(x => x.Name),
            ("isactive", false) => q.OrderBy(x => x.IsActive).ThenBy(x => x.Name),
            (_, true)           => q.OrderByDescending(x => x.Name),
            _                   => q.OrderBy(x => x.Name),
        };

        int skip = Math.Max(0, (page - 1) * pageSize);
        var items = await q.Skip(skip).Take(pageSize).ToListAsync(ct);
        return (items, totalCount);
    }

    public async Task<List<Warehouse>> GetActiveDepotsAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var q = _db.Warehouses.AsNoTracking().Where(w => w.IsActive);

        if (crisisEventId.HasValue)
            q = q.Where(w => w.CrisisEventId == crisisEventId.Value);

        return await q.OrderBy(w => w.Name).ToListAsync(ct);
    }

    public async Task AddAsync(Warehouse warehouse, CancellationToken ct = default)
        => await _db.Warehouses.AddAsync(warehouse, ct);

    public Task UpdateAsync(Warehouse warehouse, CancellationToken ct = default)
    {
        _db.Warehouses.Update(warehouse);
        return Task.CompletedTask;
    }

    public async Task<int> CountAsync(Guid? crisisEventId = null, bool? isActive = true, CancellationToken ct = default)
    {
        var q = _db.Warehouses.AsNoTracking().AsQueryable();

        if (crisisEventId.HasValue)
            q = q.Where(w => w.CrisisEventId == crisisEventId.Value);

        if (isActive.HasValue)
            q = q.Where(w => w.IsActive == isActive.Value);

        return await q.CountAsync(ct);
    }
}

// ============================================================
//  Module C: Inventory Repository
// ============================================================

/// <summary>
/// EF Core implementation of <see cref="IInventoryRepository"/> supporting search-before-pagination,
/// unit-safe unpaginated summaries, and RowVersion optimistic concurrency stock updates.
/// </summary>
public class InventoryRepository : IInventoryRepository
{
    private readonly AppDbContext _db;

    public InventoryRepository(AppDbContext db) => _db = db;

    public async Task<InventoryItem?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.InventoryItems.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<InventoryItem?> GetByResourceAndWarehouseAsync(
        Guid resourceTypeId,
        Guid warehouseId,
        CancellationToken ct = default)
        => await _db.InventoryItems.FirstOrDefaultAsync(
            x => x.ResourceTypeId == resourceTypeId && x.WarehouseId == warehouseId,
            ct);

    public async Task<(List<InventoryItem> Items, int TotalCount)> ListAsync(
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
        CancellationToken ct = default)
    {
        var q =
            from item in _db.InventoryItems.AsNoTracking()
            join rt in _db.ResourceTypes.AsNoTracking() on item.ResourceTypeId equals rt.Id
            join wh in _db.Warehouses.AsNoTracking() on item.WarehouseId equals wh.Id
            select new
            {
                Item = item,
                ResourceName = rt.Name,
                rt.Category,
                rt.Unit,
                WarehouseName = wh.Name,
            };

        if (crisisEventId.HasValue)
            q = q.Where(x => x.Item.CrisisEventId == crisisEventId.Value);

        if (warehouseId.HasValue)
            q = q.Where(x => x.Item.WarehouseId == warehouseId.Value);

        if (resourceTypeId.HasValue)
            q = q.Where(x => x.Item.ResourceTypeId == resourceTypeId.Value);

        if (category.HasValue)
            q = q.Where(x => x.Category == category.Value);

        if (lowStock.HasValue)
        {
            if (lowStock.Value)
                q = q.Where(x => (x.Item.QuantityTotal - x.Item.QuantityReserved) <= x.Item.ReorderLevel);
            else
                q = q.Where(x => (x.Item.QuantityTotal - x.Item.QuantityReserved) > x.Item.ReorderLevel);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            q = q.Where(x =>
                x.ResourceName.Contains(term) ||
                x.Unit.Contains(term) ||
                x.WarehouseName.Contains(term) ||
                (x.Item.District != null && x.Item.District.Contains(term)) ||
                (x.Item.Province != null && x.Item.Province.Contains(term)));
        }

        int totalCount = await q.CountAsync(ct);

        q = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("quantitytotal", true) or ("total", true)
                => q.OrderByDescending(x => x.Item.QuantityTotal).ThenBy(x => x.ResourceName),
            ("quantitytotal", false) or ("total", false)
                => q.OrderBy(x => x.Item.QuantityTotal).ThenBy(x => x.ResourceName),
            ("quantityreserved", true) or ("reserved", true)
                => q.OrderByDescending(x => x.Item.QuantityReserved).ThenBy(x => x.ResourceName),
            ("quantityreserved", false) or ("reserved", false)
                => q.OrderBy(x => x.Item.QuantityReserved).ThenBy(x => x.ResourceName),
            ("quantityavailable", true) or ("available", true)
                => q.OrderByDescending(x => x.Item.QuantityTotal - x.Item.QuantityReserved).ThenBy(x => x.ResourceName),
            ("quantityavailable", false) or ("available", false)
                => q.OrderBy(x => x.Item.QuantityTotal - x.Item.QuantityReserved).ThenBy(x => x.ResourceName),
            ("reorderlevel", true)
                => q.OrderByDescending(x => x.Item.ReorderLevel).ThenBy(x => x.ResourceName),
            ("reorderlevel", false)
                => q.OrderBy(x => x.Item.ReorderLevel).ThenBy(x => x.ResourceName),
            ("warehouse", true) or ("warehousename", true)
                => q.OrderByDescending(x => x.WarehouseName).ThenBy(x => x.ResourceName),
            ("warehouse", false) or ("warehousename", false)
                => q.OrderBy(x => x.WarehouseName).ThenBy(x => x.ResourceName),
            ("district", true)
                => q.OrderByDescending(x => x.Item.District ?? string.Empty).ThenBy(x => x.ResourceName),
            ("district", false)
                => q.OrderBy(x => x.Item.District ?? string.Empty).ThenBy(x => x.ResourceName),
            ("lastrestocked", true) or ("updated", true)
                => q.OrderByDescending(x => x.Item.LastRestockedUtc).ThenBy(x => x.ResourceName),
            ("lastrestocked", false) or ("updated", false)
                => q.OrderBy(x => x.Item.LastRestockedUtc).ThenBy(x => x.ResourceName),
            (_, true)
                => q.OrderByDescending(x => x.ResourceName).ThenBy(x => x.WarehouseName),
            _
                => q.OrderBy(x => x.ResourceName).ThenBy(x => x.WarehouseName),
        };

        int skip = Math.Max(0, (page - 1) * pageSize);
        var items = await q.Skip(skip).Take(pageSize).Select(x => x.Item).ToListAsync(ct);
        return (items, totalCount);
    }

    public async Task<List<InventoryItem>> GetLowStockItemsAsync(
        Guid? warehouseId = null,
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var q = _db.InventoryItems
            .AsNoTracking()
            .Where(x => (x.QuantityTotal - x.QuantityReserved) <= x.ReorderLevel);

        if (warehouseId.HasValue)
            q = q.Where(x => x.WarehouseId == warehouseId.Value);

        if (crisisEventId.HasValue)
            q = q.Where(x => x.CrisisEventId == crisisEventId.Value);

        return await q
            .OrderBy(x => x.QuantityTotal - x.QuantityReserved)
            .ThenBy(x => x.Id)
            .ToListAsync(ct);
    }

    public async Task<List<InventoryItem>> GetAvailableStockByResourceTypeAsync(
        Guid resourceTypeId,
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var q = _db.InventoryItems
            .AsNoTracking()
            .Where(x => x.ResourceTypeId == resourceTypeId && (x.QuantityTotal - x.QuantityReserved) > 0m);

        if (crisisEventId.HasValue)
            q = q.Where(x => x.CrisisEventId == crisisEventId.Value);

        return await q
            .OrderByDescending(x => x.QuantityTotal - x.QuantityReserved)
            .ThenBy(x => x.Id)
            .ToListAsync(ct);
    }

    public async Task AddAsync(InventoryItem item, CancellationToken ct = default)
        => await _db.InventoryItems.AddAsync(item, ct);

    public Task UpdateAsync(InventoryItem item, CancellationToken ct = default)
    {
        _db.InventoryItems.Update(item);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(InventoryItem item, CancellationToken ct = default)
    {
        _db.InventoryItems.Remove(item);
        return Task.CompletedTask;
    }

    public async Task<bool> TryReserveStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[] rowVersion,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
            return false;

        var item = await _db.InventoryItems.FirstOrDefaultAsync(x => x.Id == inventoryItemId, ct);
        if (item is null || !item.RowVersion.SequenceEqual(rowVersion))
            return false;

        decimal nextReserved = item.QuantityReserved + quantity;
        if (nextReserved < 0m || nextReserved > item.QuantityTotal)
            return false;

        _db.Entry(item).Property(x => x.RowVersion).OriginalValue = rowVersion;
        item.QuantityReserved = nextReserved;
        return true;
    }

    public async Task<bool> TryReleaseStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[] rowVersion,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
            return false;

        var item = await _db.InventoryItems.FirstOrDefaultAsync(x => x.Id == inventoryItemId, ct);
        if (item is null || !item.RowVersion.SequenceEqual(rowVersion))
            return false;

        decimal nextReserved = item.QuantityReserved - quantity;
        if (nextReserved < 0m || nextReserved > item.QuantityTotal)
            return false;

        _db.Entry(item).Property(x => x.RowVersion).OriginalValue = rowVersion;
        item.QuantityReserved = nextReserved;
        return true;
    }

    public async Task<bool> TryConsumeStockAsync(
        Guid inventoryItemId,
        decimal quantity,
        byte[] rowVersion,
        CancellationToken ct = default)
    {
        if (quantity <= 0m)
            return false;

        var item = await _db.InventoryItems.FirstOrDefaultAsync(x => x.Id == inventoryItemId, ct);
        if (item is null || !item.RowVersion.SequenceEqual(rowVersion))
            return false;

        decimal nextReserved = item.QuantityReserved - quantity;
        decimal nextTotal    = item.QuantityTotal - quantity;
        if (nextReserved < 0m || nextTotal < 0m || nextReserved > nextTotal)
            return false;

        _db.Entry(item).Property(x => x.RowVersion).OriginalValue = rowVersion;
        item.QuantityReserved = nextReserved;
        item.QuantityTotal    = nextTotal;
        return true;
    }

    public async Task<(int TotalItems, decimal TotalQuantity, decimal ReservedQuantity)> GetWarehouseAggregateAsync(
        Guid warehouseId,
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var q = _db.InventoryItems.AsNoTracking().Where(x => x.WarehouseId == warehouseId);
        if (crisisEventId.HasValue)
            q = q.Where(x => x.CrisisEventId == crisisEventId.Value);

        var row = await q
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count    = g.Count(),
                Total    = g.Sum(x => x.QuantityTotal),
                Reserved = g.Sum(x => x.QuantityReserved),
            })
            .FirstOrDefaultAsync(ct);

        return row is null ? (0, 0m, 0m) : (row.Count, row.Total, row.Reserved);
    }

    public async Task<Dictionary<Guid, (int TotalItems, decimal TotalQuantity, decimal ReservedQuantity)>> GetWarehouseAggregatesAsync(
        IEnumerable<Guid> warehouseIds,
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var ids = warehouseIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, (int, decimal, decimal)>();

        var q = _db.InventoryItems.AsNoTracking().Where(x => ids.Contains(x.WarehouseId));
        if (crisisEventId.HasValue)
            q = q.Where(x => x.CrisisEventId == crisisEventId.Value);

        var rows = await q
            .GroupBy(x => x.WarehouseId)
            .Select(g => new
            {
                WarehouseId = g.Key,
                Count       = g.Count(),
                Total       = g.Sum(x => x.QuantityTotal),
                Reserved    = g.Sum(x => x.QuantityReserved),
            })
            .ToListAsync(ct);

        return rows.ToDictionary(
            r => r.WarehouseId,
            r => (r.Count, r.Total, r.Reserved));
    }

    public async Task<List<(Guid WarehouseId, ResourceCategory Category, string Unit, int ItemCount, decimal TotalQuantity, decimal ReservedQuantity, int LowStockCount)>> GetUnitAwareSummaryBreakdownAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var baseQ =
            from item in _db.InventoryItems.AsNoTracking()
            join rt in _db.ResourceTypes.AsNoTracking() on item.ResourceTypeId equals rt.Id
            where !crisisEventId.HasValue || item.CrisisEventId == crisisEventId.Value
            select new
            {
                item.WarehouseId,
                rt.Category,
                rt.Unit,
                item.QuantityTotal,
                item.QuantityReserved,
                IsLow = (item.QuantityTotal - item.QuantityReserved) <= item.ReorderLevel ? 1 : 0,
            };

        var rows = await baseQ
            .GroupBy(x => new { x.WarehouseId, x.Category, x.Unit })
            .Select(g => new
            {
                g.Key.WarehouseId,
                g.Key.Category,
                g.Key.Unit,
                ItemCount        = g.Count(),
                TotalQuantity    = g.Sum(x => x.QuantityTotal),
                ReservedQuantity = g.Sum(x => x.QuantityReserved),
                LowStockCount    = g.Sum(x => x.IsLow),
            })
            .ToListAsync(ct);

        return rows
            .Select(r => (r.WarehouseId, r.Category, r.Unit, r.ItemCount, r.TotalQuantity, r.ReservedQuantity, r.LowStockCount))
            .ToList();
    }

    public async Task<(decimal TotalQuantity, decimal ReservedQuantity, decimal AvailableQuantity, int LowStockCount)> GetSummaryTotalsAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var q = _db.InventoryItems.AsNoTracking().AsQueryable();
        if (crisisEventId.HasValue)
            q = q.Where(x => x.CrisisEventId == crisisEventId.Value);

        var row = await q
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total    = g.Sum(x => x.QuantityTotal),
                Reserved = g.Sum(x => x.QuantityReserved),
                LowCount = g.Count(x => (x.QuantityTotal - x.QuantityReserved) <= x.ReorderLevel),
            })
            .FirstOrDefaultAsync(ct);

        if (row is null)
            return (0m, 0m, 0m, 0);

        decimal available = Math.Max(0m, row.Total - row.Reserved);
        return (row.Total, row.Reserved, available, row.LowCount);
    }
}

// ============================================================
//  Module C: ResourceAllocation Repository
// ============================================================

/// <summary>EF Core implementation of <see cref="IResourceAllocationRepository"/>.</summary>
public class ResourceAllocationRepository : IResourceAllocationRepository
{
    private readonly AppDbContext _db;

    public ResourceAllocationRepository(AppDbContext db) => _db = db;

    public async Task<ResourceAllocation?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.ResourceAllocations.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<List<ResourceAllocation>> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default)
        => await _db.ResourceAllocations
            .Where(x => x.RequestId == requestId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task<List<ResourceAllocation>> GetByInventoryItemIdAsync(Guid inventoryItemId, CancellationToken ct = default)
        => await _db.ResourceAllocations
            .Where(x => x.InventoryItemId == inventoryItemId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task<(List<ResourceAllocation> Items, int TotalCount)> ListAsync(
        Guid? requestId,
        Guid? inventoryItemId,
        Guid? warehouseId,
        AllocationStatus? status,
        string? search,
        int page,
        int pageSize,
        string? sortBy,
        bool sortDescending,
        CancellationToken ct = default)
    {
        var q =
            from a in _db.ResourceAllocations.AsNoTracking()
            join req in _db.AssistanceRequests.AsNoTracking() on a.RequestId equals req.Id
            join item in _db.InventoryItems.AsNoTracking() on a.InventoryItemId equals item.Id
            join rt in _db.ResourceTypes.AsNoTracking() on item.ResourceTypeId equals rt.Id
            join wh in _db.Warehouses.AsNoTracking() on item.WarehouseId equals wh.Id
            select new
            {
                Allocation   = a,
                item.WarehouseId,
                RequestRef   = req.ReferenceNumber,
                ResourceName = rt.Name,
                WarehouseName = wh.Name,
            };

        if (requestId.HasValue)
            q = q.Where(x => x.Allocation.RequestId == requestId.Value);

        if (inventoryItemId.HasValue)
            q = q.Where(x => x.Allocation.InventoryItemId == inventoryItemId.Value);

        if (warehouseId.HasValue)
            q = q.Where(x => x.WarehouseId == warehouseId.Value);

        if (status.HasValue)
            q = q.Where(x => x.Allocation.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            q = q.Where(x =>
                (x.Allocation.RecipientLabel != null && x.Allocation.RecipientLabel.Contains(term)) ||
                (x.Allocation.Notes != null && x.Allocation.Notes.Contains(term)) ||
                x.RequestRef.Contains(term) ||
                x.ResourceName.Contains(term) ||
                x.WarehouseName.Contains(term));
        }

        int totalCount = await q.CountAsync(ct);

        q = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("quantity", true)      => q.OrderByDescending(x => x.Allocation.Quantity).ThenByDescending(x => x.Allocation.CreatedAtUtc),
            ("quantity", false)     => q.OrderBy(x => x.Allocation.Quantity).ThenBy(x => x.Allocation.CreatedAtUtc),
            ("status", true)        => q.OrderByDescending(x => x.Allocation.Status).ThenByDescending(x => x.Allocation.CreatedAtUtc),
            ("status", false)       => q.OrderBy(x => x.Allocation.Status).ThenBy(x => x.Allocation.CreatedAtUtc),
            ("priorityscore", true) => q.OrderByDescending(x => x.Allocation.PriorityScoreAtAllocation ?? 0m).ThenByDescending(x => x.Allocation.CreatedAtUtc),
            ("priorityscore", false)=> q.OrderBy(x => x.Allocation.PriorityScoreAtAllocation ?? 0m).ThenBy(x => x.Allocation.CreatedAtUtc),
            ("recipient", true)     => q.OrderByDescending(x => x.Allocation.RecipientLabel ?? string.Empty),
            ("recipient", false)    => q.OrderBy(x => x.Allocation.RecipientLabel ?? string.Empty),
            (_, false)              => q.OrderBy(x => x.Allocation.CreatedAtUtc),
            _                       => q.OrderByDescending(x => x.Allocation.CreatedAtUtc),
        };

        int skip = Math.Max(0, (page - 1) * pageSize);
        var items = await q.Skip(skip).Take(pageSize).Select(x => x.Allocation).ToListAsync(ct);
        return (items, totalCount);
    }

    public async Task<List<ResourceAllocation>> GetAlternativesForAllocationAsync(
        Guid primaryAllocationId,
        CancellationToken ct = default)
        => await _db.ResourceAllocations
            .Where(x => x.AlternativeOfAllocationId == primaryAllocationId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task<int> GetActiveAllocationsCountAsync(Guid? warehouseId = null, CancellationToken ct = default)
    {
        var q =
            from a in _db.ResourceAllocations.AsNoTracking()
            join item in _db.InventoryItems.AsNoTracking() on a.InventoryItemId equals item.Id
            where a.Status == AllocationStatus.Allocated || a.Status == AllocationStatus.Dispatched
            select new { a, item.WarehouseId };

        if (warehouseId.HasValue)
            q = q.Where(x => x.WarehouseId == warehouseId.Value);

        return await q.CountAsync(ct);
    }

    public async Task<Dictionary<AllocationStatus, int>> GetStatusCountsAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var q =
            from a in _db.ResourceAllocations.AsNoTracking()
            join req in _db.AssistanceRequests.AsNoTracking() on a.RequestId equals req.Id
            where !crisisEventId.HasValue || req.CrisisEventId == crisisEventId.Value
            select a.Status;

        var rows = await q
            .GroupBy(status => status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return rows.ToDictionary(r => r.Status, r => r.Count);
    }

    public async Task AddAsync(ResourceAllocation allocation, CancellationToken ct = default)
        => await _db.ResourceAllocations.AddAsync(allocation, ct);

    public async Task AddRangeAsync(IEnumerable<ResourceAllocation> allocations, CancellationToken ct = default)
        => await _db.ResourceAllocations.AddRangeAsync(allocations, ct);

    public Task UpdateAsync(ResourceAllocation allocation, CancellationToken ct = default)
    {
        _db.ResourceAllocations.Update(allocation);
        return Task.CompletedTask;
    }
}

// ============================================================
//  Module C: DispatchRecord Repository
// ============================================================

/// <summary>EF Core implementation of <see cref="IDispatchRecordRepository"/>.</summary>
public class DispatchRecordRepository : IDispatchRecordRepository
{
    private readonly AppDbContext _db;

    public DispatchRecordRepository(AppDbContext db) => _db = db;

    public async Task<DispatchRecord?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.DispatchRecords.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<DispatchRecord?> GetByAllocationIdAsync(Guid resourceAllocationId, CancellationToken ct = default)
        => await _db.DispatchRecords
            .Where(x => x.ResourceAllocationId == resourceAllocationId)
            .OrderByDescending(x => x.Status != DispatchStatus.Failed)
            .ThenByDescending(x => x.DeliveredAtUtc ?? x.DispatchedAtUtc ?? DateTime.MinValue)
            .FirstOrDefaultAsync(ct);

    public async Task<(List<DispatchRecord> Items, int TotalCount)> ListAsync(
        Guid? resourceAllocationId,
        DispatchStatus? status,
        string? search,
        int page,
        int pageSize,
        string? sortBy,
        bool sortDescending,
        CancellationToken ct = default)
    {
        var q = _db.DispatchRecords.AsNoTracking().AsQueryable();

        if (resourceAllocationId.HasValue)
            q = q.Where(x => x.ResourceAllocationId == resourceAllocationId.Value);

        if (status.HasValue)
            q = q.Where(x => x.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            q = q.Where(x =>
                x.DriverName.Contains(term) ||
                x.DriverPhone.Contains(term) ||
                x.VehicleDescription.Contains(term) ||
                (x.Notes != null && x.Notes.Contains(term)));
        }

        int totalCount = await q.CountAsync(ct);

        q = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("status", true)        => q.OrderByDescending(x => x.Status).ThenBy(x => x.DriverName),
            ("status", false)       => q.OrderBy(x => x.Status).ThenBy(x => x.DriverName),
            ("drivername", true)    => q.OrderByDescending(x => x.DriverName),
            ("drivername", false)   => q.OrderBy(x => x.DriverName),
            ("distance", true)      => q.OrderByDescending(x => x.RouteDistanceKm ?? 0m),
            ("distance", false)     => q.OrderBy(x => x.RouteDistanceKm ?? 0m),
            ("deliveredat", true)   => q.OrderByDescending(x => x.DeliveredAtUtc),
            ("deliveredat", false)  => q.OrderBy(x => x.DeliveredAtUtc),
            (_, false)              => q.OrderBy(x => x.DispatchedAtUtc ?? DateTime.MaxValue).ThenBy(x => x.Id),
            _                       => q.OrderByDescending(x => x.DispatchedAtUtc ?? DateTime.MinValue).ThenByDescending(x => x.Id),
        };

        int skip = Math.Max(0, (page - 1) * pageSize);
        var items = await q.Skip(skip).Take(pageSize).ToListAsync(ct);
        return (items, totalCount);
    }

    public async Task<int> GetPendingDispatchesCountAsync(CancellationToken ct = default)
        => await _db.DispatchRecords.CountAsync(
            x => x.Status == DispatchStatus.Scheduled || x.Status == DispatchStatus.InTransit,
            ct);

    public async Task<Dictionary<DispatchStatus, int>> GetStatusCountsAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var q =
            from d in _db.DispatchRecords.AsNoTracking()
            join a in _db.ResourceAllocations.AsNoTracking() on d.ResourceAllocationId equals a.Id
            join req in _db.AssistanceRequests.AsNoTracking() on a.RequestId equals req.Id
            where !crisisEventId.HasValue || req.CrisisEventId == crisisEventId.Value
            select d.Status;

        var rows = await q
            .GroupBy(status => status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return rows.ToDictionary(r => r.Status, r => r.Count);
    }

    public async Task AddAsync(DispatchRecord record, CancellationToken ct = default)
        => await _db.DispatchRecords.AddAsync(record, ct);

    public Task UpdateAsync(DispatchRecord record, CancellationToken ct = default)
    {
        _db.DispatchRecords.Update(record);
        return Task.CompletedTask;
    }
}

// ============================================================
//  Module C: PartnerRequest Repository
// ============================================================

/// <summary>EF Core implementation of <see cref="IPartnerRequestRepository"/>.</summary>
public class PartnerRequestRepository : IPartnerRequestRepository
{
    private readonly AppDbContext _db;

    public PartnerRequestRepository(AppDbContext db) => _db = db;

    public async Task<PartnerRequest?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.PartnerRequests.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<(List<PartnerRequest> Items, int TotalCount)> ListAsync(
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
        Guid? involvedOrganisationId = null)
    {
        var q =
            from pr in _db.PartnerRequests.AsNoTracking()
            join fromOrg in _db.Organisations.AsNoTracking() on pr.RequestingOrganisationId equals fromOrg.Id
            join toOrg in _db.Organisations.AsNoTracking() on pr.PartnerOrganisationId equals toOrg.Id
            join rt in _db.ResourceTypes.AsNoTracking() on pr.ResourceTypeId equals rt.Id into rtJoin
            from rtOpt in rtJoin.DefaultIfEmpty()
            select new
            {
                PartnerRequest = pr,
                FromOrgName    = fromOrg.Name,
                ToOrgName      = toOrg.Name,
                ResourceName   = rtOpt != null ? rtOpt.Name : null,
            };

        if (crisisEventId.HasValue)
            q = q.Where(x => x.PartnerRequest.CrisisEventId == crisisEventId.Value);

        if (involvedOrganisationId.HasValue)
            q = q.Where(x =>
                x.PartnerRequest.RequestingOrganisationId == involvedOrganisationId.Value ||
                x.PartnerRequest.PartnerOrganisationId == involvedOrganisationId.Value);

        if (toOrganisationId.HasValue)
            q = q.Where(x => x.PartnerRequest.PartnerOrganisationId == toOrganisationId.Value);

        if (fromOrganisationId.HasValue)
            q = q.Where(x => x.PartnerRequest.RequestingOrganisationId == fromOrganisationId.Value);

        if (type.HasValue)
            q = q.Where(x => x.PartnerRequest.Type == type.Value);

        if (status.HasValue)
            q = q.Where(x => x.PartnerRequest.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            q = q.Where(x =>
                x.PartnerRequest.Description.Contains(term) ||
                x.FromOrgName.Contains(term) ||
                x.ToOrgName.Contains(term) ||
                (x.ResourceName != null && x.ResourceName.Contains(term)));
        }

        int totalCount = await q.CountAsync(ct);

        q = (sortBy?.Trim().ToLowerInvariant(), sortDescending) switch
        {
            ("status", true)      => q.OrderByDescending(x => x.PartnerRequest.Status).ThenByDescending(x => x.PartnerRequest.CreatedAtUtc),
            ("status", false)     => q.OrderBy(x => x.PartnerRequest.Status).ThenBy(x => x.PartnerRequest.CreatedAtUtc),
            ("type", true)        => q.OrderByDescending(x => x.PartnerRequest.Type).ThenByDescending(x => x.PartnerRequest.CreatedAtUtc),
            ("type", false)       => q.OrderBy(x => x.PartnerRequest.Type).ThenBy(x => x.PartnerRequest.CreatedAtUtc),
            ("quantity", true)    => q.OrderByDescending(x => x.PartnerRequest.Quantity ?? 0m).ThenByDescending(x => x.PartnerRequest.CreatedAtUtc),
            ("quantity", false)   => q.OrderBy(x => x.PartnerRequest.Quantity ?? 0m).ThenBy(x => x.PartnerRequest.CreatedAtUtc),
            ("respondedat", true) => q.OrderByDescending(x => x.PartnerRequest.RespondedAtUtc).ThenByDescending(x => x.PartnerRequest.CreatedAtUtc),
            ("respondedat", false)=> q.OrderBy(x => x.PartnerRequest.RespondedAtUtc).ThenBy(x => x.PartnerRequest.CreatedAtUtc),
            (_, false)            => q.OrderBy(x => x.PartnerRequest.CreatedAtUtc),
            _                     => q.OrderByDescending(x => x.PartnerRequest.CreatedAtUtc),
        };

        int skip = Math.Max(0, (page - 1) * pageSize);
        var items = await q.Skip(skip).Take(pageSize).Select(x => x.PartnerRequest).ToListAsync(ct);
        return (items, totalCount);
    }

    public async Task<int> GetPendingCountAsync(Guid? toOrganisationId = null, CancellationToken ct = default)
    {
        var q = _db.PartnerRequests.AsNoTracking().Where(x => x.Status == PartnerRequestStatus.Pending);

        if (toOrganisationId.HasValue)
            q = q.Where(x => x.PartnerOrganisationId == toOrganisationId.Value);

        return await q.CountAsync(ct);
    }

    public async Task<List<PartnerRequest>> GetPendingResourceRequestsAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default)
    {
        var q = _db.PartnerRequests
            .AsNoTracking()
            .Where(x => x.Status == PartnerRequestStatus.Pending && x.Type == PartnerRequestType.ResourceRequest);

        if (crisisEventId.HasValue)
            q = q.Where(x => x.CrisisEventId == crisisEventId.Value);

        return await q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task AddAsync(PartnerRequest request, CancellationToken ct = default)
        => await _db.PartnerRequests.AddAsync(request, ct);

    public Task UpdateAsync(PartnerRequest request, CancellationToken ct = default)
    {
        _db.PartnerRequests.Update(request);
        return Task.CompletedTask;
    }
}
