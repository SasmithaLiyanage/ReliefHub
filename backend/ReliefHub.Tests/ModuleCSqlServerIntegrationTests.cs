using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services.Logistics;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Persistence;
using ReliefHub.Infrastructure.Repositories;
using ReliefHub.Infrastructure.Services;
using Xunit;

namespace ReliefHub.Tests;

/// <summary>
/// Real SQL Server LocalDB relational integration tests verifying EF Core RowVersion
/// optimistic concurrency, SQL Server UPDLOCK/HOLDLOCK request and allocation row locking,
/// atomic compare-and-set HITL recommendation claiming, transaction rollbacks, search-before-pagination,
/// Outbox/Audit atomicity, and full end-to-end allocation-to-delivery stock lifecycle.
/// Uses an isolated disposable database per test class instance so the dev DB is never touched.
/// </summary>
public class ModuleCSqlServerIntegrationTests : IAsyncLifetime
{
    private readonly string _dbName = $"ReliefHub_ModuleCTest_{Guid.NewGuid():N}";
    private string ConnectionString =>
        $"Server=(localdb)\\MSSQLLocalDB;Database={_dbName};Trusted_Connection=True;TrustServerCertificate=True";

    private DbContextOptions<AppDbContext> CreateDbOptions() =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

    private AppDbContext CreateDbContext() => new(CreateDbOptions());

    public async Task InitializeAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.EnsureDeletedAsync();
    }

    private sealed record ScopeBundle(
        AppDbContext Db,
        IInventoryService InventoryService,
        IAllocationService AllocationService,
        IDispatchService DispatchService,
        ILogisticsSummaryService SummaryService) : IDisposable
    {
        public void Dispose() => Db.Dispose();
    }

    private ScopeBundle CreateServiceScope(IMapService? mapService = null)
    {
        var db        = CreateDbContext();
        var ctxRepo   = new LogisticsContextRepository(db);
        var rtRepo    = new ResourceTypeRepository(db);
        var whRepo    = new WarehouseRepository(db);
        var invRepo   = new InventoryRepository(db);
        var allocRepo = new ResourceAllocationRepository(db);
        var dispRepo  = new DispatchRecordRepository(db);
        var reqRepo   = new AssistanceRequestRepository(db);
        var histRepo  = new RequestHistoryRepository(db);
        var aiRepo    = new AiRecommendationRepository(db);
        var decRepo   = new HumanDecisionRepository(db);
        var userRepo  = new UserRepository(db);
        var audit     = new AuditService(db);
        var outbox    = new OutboxService(db);

        if (mapService is null)
        {
            var mockMap = new Mock<IMapService>();
            mockMap.Setup(m => m.GetRouteAsync(
                    It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new RouteResultDto(8.5m, 20, "osrm", false));
            mapService = mockMap.Object;
        }

        var strategy = new MultiConstraintAllocationStrategy();
        var resolver = new ShortageResolver(strategy);

        var invSvc = new InventoryService(
            invRepo, rtRepo, whRepo, allocRepo, ctxRepo, userRepo, db, audit, outbox);

        var allocSvc = new AllocationService(
            allocRepo, invRepo, whRepo, rtRepo, dispRepo, ctxRepo, reqRepo, histRepo,
            aiRepo, decRepo, userRepo, invSvc, strategy, resolver, mapService, db, audit, outbox);

        var dispSvc = new DispatchService(
            dispRepo, allocRepo, reqRepo, invRepo, whRepo, allocSvc, ctxRepo, mapService, userRepo, db, audit, outbox);

        var sumSvc = new LogisticsSummaryService(
            whRepo, rtRepo, invRepo, allocRepo, dispRepo, reqRepo, ctxRepo);

        return new ScopeBundle(db, invSvc, allocSvc, dispSvc, sumSvc);
    }

    private async Task<(User Coordinator, User LogisticsMgr, Organisation Org, CrisisEvent Crisis, ResourceType Rt, Warehouse Wh1, Warehouse Wh2, InventoryItem InvItem1, InventoryItem InvItem2, AssistanceRequest Request)> SeedScenarioAsync(
        decimal wh1Qty = 100m,
        decimal wh2Qty = 40m,
        Priority priority = Priority.High)
    {
        await using var db = CreateDbContext();

        var org = new Organisation { Id = Guid.NewGuid(), Name = "Test Org", Type = OrganisationType.Government, IsActive = true };
        var coord = new User { Id = Guid.NewGuid(), Email = $"coord_{Guid.NewGuid():N}@test.lk", FullName = "Coord Test", Role = UserRole.EmergencyCoordinator, OrganisationId = org.Id, PasswordHash = "x", IsActive = true };
        var mgr = new User { Id = Guid.NewGuid(), Email = $"mgr_{Guid.NewGuid():N}@test.lk", FullName = "Mgr Test", Role = UserRole.ResourceManager, OrganisationId = org.Id, PasswordHash = "x", IsActive = true };
        var citizen = new User { Id = Guid.NewGuid(), Email = $"cit_{Guid.NewGuid():N}@test.lk", FullName = "Citizen Test", Role = UserRole.Citizen, PasswordHash = "x", IsActive = true };
        var crisis = new CrisisEvent { Id = Guid.NewGuid(), Name = "Test Flood", Type = CrisisType.Flood, Severity = Severity.High, Status = CrisisStatus.Active, CreatedByUserId = coord.Id };

        var rt = new ResourceType { Id = Guid.NewGuid(), Name = $"Drinking Water {Guid.NewGuid():N}"[..30], Category = ResourceCategory.Water, Unit = "litre", IsPerishable = false };
        var wh1 = new Warehouse { Id = Guid.NewGuid(), Name = "Peliyagoda Depot", OrganisationId = org.Id, CrisisEventId = crisis.Id, AddressText = "Peliyagoda", District = "Gampaha", Province = "Western", Latitude = 6.96m, Longitude = 79.88m, IsActive = true };
        var wh2 = new Warehouse { Id = Guid.NewGuid(), Name = "Colombo Depot", OrganisationId = org.Id, CrisisEventId = crisis.Id, AddressText = "Colombo 09", District = "Colombo", Province = "Western", Latitude = 6.93m, Longitude = 79.86m, IsActive = true };

        var item1 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh1.Id, CrisisEventId = crisis.Id, District = "Gampaha", Province = "Western", QuantityTotal = wh1Qty, QuantityReserved = 0m, ReorderLevel = 20m };
        var item2 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh2.Id, CrisisEventId = crisis.Id, District = "Colombo", Province = "Western", QuantityTotal = wh2Qty, QuantityReserved = 0m, ReorderLevel = 10m };

        var hh = new HouseholdProfile { Id = Guid.NewGuid(), UserId = citizen.Id, HouseholdName = "Citizen Test", AddressText = "Kelaniya", MemberCount = 4, HasElderly = true, HasChildren = true };
        var req = new AssistanceRequest
        {
            Id = Guid.NewGuid(),
            ReferenceNumber = $"REQ-{Random.Shared.Next(100000, 999999)}",
            RequesterUserId = citizen.Id,
            HouseholdProfileId = hh.Id,
            CrisisEventId = crisis.Id,
            Category = RequestCategory.Water,
            Title = "Need clean water",
            Description = "Flooded house needs clean water",
            AddressText = "Kelaniya",
            District = "Gampaha",
            Province = "Western",
            Latitude = 6.955m,
            Longitude = 79.905m,
            Priority = priority,
            DeclaredPriority = priority,
            PriorityScore = priority == Priority.Critical ? 95m : 75m,
            Status = RequestStatus.Approved,
        };

        db.Organisations.Add(org);
        db.Users.AddRange(coord, mgr, citizen);
        db.CrisisEvents.Add(crisis);
        db.ResourceTypes.Add(rt);
        db.Warehouses.AddRange(wh1, wh2);
        db.InventoryItems.AddRange(item1, item2);
        db.HouseholdProfiles.Add(hh);
        db.AssistanceRequests.Add(req);
        await db.SaveChangesAsync();

        return (coord, mgr, org, crisis, rt, wh1, wh2, item1, item2, req);
    }

    [Fact]
    public async Task SqlServer_ConcurrentOverReservation_AllowsOnlyOneSuccessAndPreservesStockInvariants()
    {
        var data = await SeedScenarioAsync(wh1Qty: 100m, wh2Qty: 0m);

        using var s1 = CreateServiceScope();
        using var s2 = CreateServiceScope();

        var t1 = Task.Run(() => s1.InventoryService.ReserveStockAsync(data.InvItem1.Id, 60m, maxRetries: 3));
        var t2 = Task.Run(() => s2.InventoryService.ReserveStockAsync(data.InvItem1.Id, 60m, maxRetries: 3));

        int successes = 0;
        int conflicts = 0;

        foreach (var t in new[] { t1, t2 })
        {
            try
            {
                await t;
                successes++;
            }
            catch (AppException ex) when (ex.StatusCode == 409)
            {
                conflicts++;
            }
        }

        Assert.Equal(1, successes);
        Assert.Equal(1, conflicts);

        await using var verifyDb = CreateDbContext();
        var item = await verifyDb.InventoryItems.AsNoTracking().SingleAsync(x => x.Id == data.InvItem1.Id);
        Assert.Equal(100m, item.QuantityTotal);
        Assert.Equal(60m, item.QuantityReserved);
        Assert.Equal(40m, item.QuantityAvailable);
    }

    [Fact]
    public async Task SqlServer_ConcurrentHitlApprovals_ClaimAtomicallyWithZeroDuplicateAllocations()
    {
        var data = await SeedScenarioAsync(wh1Qty: 100m, wh2Qty: 0m);

        // Propose (creates Pending ResourceMatch recommendation; stock remains unreserved)
        Guid recId;
        using (var proposeScope = CreateServiceScope())
        {
            var proposal = await proposeScope.AllocationService.ProposeAsync(
                new ProposeAllocationRequest { RequestId = data.Request.Id, ResourceTypeId = data.Rt.Id, RequestedQuantity = 60m, Unit = "litre" },
                data.LogisticsMgr.Id, data.LogisticsMgr.Role);
            recId = proposal.AiRecommendationId!.Value;
        }

        // Two concurrent HITL approvals across separate DbContexts
        using var s1 = CreateServiceScope();
        using var s2 = CreateServiceScope();

        var t1 = Task.Run(() => s1.AllocationService.DecideRecommendationAsync(
            recId, new ApproveAllocationRecommendationRequest { Decision = DecisionType.Approve }, data.Coordinator.Id, data.Coordinator.Role));
        var t2 = Task.Run(() => s2.AllocationService.DecideRecommendationAsync(
            recId, new ApproveAllocationRecommendationRequest { Decision = DecisionType.Approve }, data.Coordinator.Id, data.Coordinator.Role));

        int successes = 0;
        int conflicts = 0;

        foreach (var t in new[] { t1, t2 })
        {
            try
            {
                await t;
                successes++;
            }
            catch (AppException ex) when (ex.StatusCode == 409)
            {
                conflicts++;
            }
        }

        Assert.Equal(1, successes);
        Assert.Equal(1, conflicts);

        await using var verifyDb = CreateDbContext();
        Assert.Equal(1, await verifyDb.HumanDecisions.CountAsync(d => d.AiRecommendationId == recId));
        Assert.Equal(1, await verifyDb.ResourceAllocations.CountAsync(a => a.RequestId == data.Request.Id));

        var item = await verifyDb.InventoryItems.AsNoTracking().SingleAsync(i => i.Id == data.InvItem1.Id);
        Assert.Equal(60m, item.QuantityReserved);
        Assert.Equal(40m, item.QuantityAvailable);
    }

    [Fact]
    public async Task SqlServer_RequestRowLock_PreventsConcurrentCrossWarehouseOverAllocationBeyondApprovedDemand()
    {
        var data = await SeedScenarioAsync(wh1Qty: 100m, wh2Qty: 100m);

        // Create & approve an AI recommendation establishing RequestedQuantity = 100, and allocate 60 from Item1
        using (var setupScope = CreateServiceScope())
        {
            var prop = await setupScope.AllocationService.ProposeAsync(
                new ProposeAllocationRequest { RequestId = data.Request.Id, ResourceTypeId = data.Rt.Id, RequestedQuantity = 100m, Unit = "litre" },
                data.Coordinator.Id, data.Coordinator.Role);

            await setupScope.AllocationService.DecideRecommendationAsync(
                prop.AiRecommendationId!.Value,
                new ApproveAllocationRecommendationRequest
                {
                    Decision = DecisionType.Modify,
                    SelectedSegments = new List<ApprovedAllocationSegmentInput> { new(data.InvItem1.Id, 60m) }
                },
                data.Coordinator.Id, data.Coordinator.Role);
        }

        // Remaining demand is 40. Now two concurrent direct allocations against DIFFERENT items (Item2 + newly created Item3)
        // each try to allocate 40 units -> LockRequestForAllocationAsync (UPDLOCK, HOLDLOCK) must serialize them!
        Guid item3Id;
        await using (var db = CreateDbContext())
        {
            var wh3 = new Warehouse { Id = Guid.NewGuid(), Name = "Negombo Depot", OrganisationId = data.Org.Id, CrisisEventId = data.Crisis.Id, AddressText = "Negombo", IsActive = true };
            var item3 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = data.Rt.Id, WarehouseId = wh3.Id, CrisisEventId = data.Crisis.Id, QuantityTotal = 100m, QuantityReserved = 0m, ReorderLevel = 10m };
            db.Warehouses.Add(wh3);
            db.InventoryItems.Add(item3);
            await db.SaveChangesAsync();
            item3Id = item3.Id;
        }

        using var s1 = CreateServiceScope();
        using var s2 = CreateServiceScope();

        var t1 = Task.Run(() => s1.AllocationService.CreateDirectAllocationAsync(
            new CreateAllocationRequest { RequestId = data.Request.Id, ResourceId = data.InvItem2.Id, Quantity = 40m },
            data.Coordinator.Id, data.Coordinator.Role));
        var t2 = Task.Run(() => s2.AllocationService.CreateDirectAllocationAsync(
            new CreateAllocationRequest { RequestId = data.Request.Id, ResourceId = item3Id, Quantity = 40m },
            data.Coordinator.Id, data.Coordinator.Role));

        int successes = 0;
        int rejections = 0;
        foreach (var t in new[] { t1, t2 })
        {
            try
            {
                await t;
                successes++;
            }
            catch (AppException ex) when (ex.StatusCode is 409 or 422)
            {
                rejections++;
            }
        }

        Assert.Equal(1, successes);
        Assert.Equal(1, rejections);

        await using var verifyDb = CreateDbContext();
        decimal totalAllocated = await verifyDb.ResourceAllocations
            .Where(a => a.RequestId == data.Request.Id)
            .SumAsync(a => a.Quantity);
        Assert.Equal(100m, totalAllocated);
    }

    [Fact]
    public async Task SqlServer_FullLifecycle_Proposal_Approval_ConcurrentDispatchLock_Delivery_AuditAndOutbox()
    {
        var data = await SeedScenarioAsync(wh1Qty: 100m, wh2Qty: 0m);

        // 1. Proposal -> no reservation
        Guid recId;
        using (var s = CreateServiceScope())
        {
            var proposal = await s.AllocationService.ProposeAsync(
                new ProposeAllocationRequest { RequestId = data.Request.Id, ResourceTypeId = data.Rt.Id, RequestedQuantity = 60m },
                data.LogisticsMgr.Id, data.LogisticsMgr.Role);
            recId = proposal.AiRecommendationId!.Value;
        }

        // 2. Approval -> Total 100, Reserved 60, Available 40
        Guid allocId;
        using (var s = CreateServiceScope())
        {
            var approved = await s.AllocationService.DecideRecommendationAsync(
                recId, new ApproveAllocationRecommendationRequest { Decision = DecisionType.Approve },
                data.LogisticsMgr.Id, data.LogisticsMgr.Role);
            allocId = approved.Allocations[0].Id;
        }

        await using (var db = CreateDbContext())
        {
            var item = await db.InventoryItems.AsNoTracking().SingleAsync(x => x.Id == data.InvItem1.Id);
            Assert.Equal((100m, 60m, 40m), (item.QuantityTotal, item.QuantityReserved, item.QuantityAvailable));
        }

        // 3. Concurrent dispatch scheduling -> exactly ONE succeeds (LockAllocationForDispatchAsync)
        using var ds1 = CreateServiceScope();
        using var ds2 = CreateServiceScope();

        var dt1 = Task.Run(() => ds1.DispatchService.CreateAsync(
            new CreateDispatchRequest { ResourceAllocationId = allocId, VehicleDescription = "Van A", DriverName = "Driver 1", DriverPhone = "+94770001111" },
            data.LogisticsMgr.Id, data.LogisticsMgr.Role));
        var dt2 = Task.Run(() => ds2.DispatchService.CreateAsync(
            new CreateDispatchRequest { ResourceAllocationId = allocId, VehicleDescription = "Van B", DriverName = "Driver 2", DriverPhone = "+94770002222" },
            data.LogisticsMgr.Id, data.LogisticsMgr.Role));

        Guid dispatchId = Guid.Empty;
        int dSuccess = 0, dConflict = 0;
        foreach (var t in new[] { dt1, dt2 })
        {
            try
            {
                var res = await t;
                dispatchId = res.Id;
                dSuccess++;
            }
            catch (AppException ex) when (ex.StatusCode == 409)
            {
                dConflict++;
            }
        }
        Assert.Equal(1, dSuccess);
        Assert.Equal(1, dConflict);

        // 4. InTransit -> Total 100, Reserved 60, Available 40
        using (var s = CreateServiceScope())
        {
            await s.DispatchService.UpdateStatusAsync(
                dispatchId, new UpdateDispatchStatusRequest { Status = DispatchStatus.InTransit },
                data.LogisticsMgr.Id, data.LogisticsMgr.Role);
        }

        await using (var db = CreateDbContext())
        {
            var item = await db.InventoryItems.AsNoTracking().SingleAsync(x => x.Id == data.InvItem1.Id);
            Assert.Equal((100m, 60m, 40m), (item.QuantityTotal, item.QuantityReserved, item.QuantityAvailable));
        }

        // 5. Delivered -> Total 40, Reserved 0, Available 40; Request=Delivered; Audit & Outbox persisted
        using (var s = CreateServiceScope())
        {
            await s.DispatchService.UpdateStatusAsync(
                dispatchId, new UpdateDispatchStatusRequest { Status = DispatchStatus.Delivered },
                data.LogisticsMgr.Id, data.LogisticsMgr.Role);

            // Search before pagination check on AllocationRepository
            var paged = await s.AllocationService.ListAsync(new AllocationFilterParams(Search: data.Request.ReferenceNumber, Page: 1, PageSize: 10));
            Assert.Equal(1, paged.TotalCount);
            Assert.Equal(AllocationStatus.Delivered, paged.Items[0].Status);
        }

        await using (var db = CreateDbContext())
        {
            var item = await db.InventoryItems.AsNoTracking().SingleAsync(x => x.Id == data.InvItem1.Id);
            Assert.Equal((40m, 0m, 40m), (item.QuantityTotal, item.QuantityReserved, item.QuantityAvailable));

            var req = await db.AssistanceRequests.AsNoTracking().SingleAsync(r => r.Id == data.Request.Id);
            Assert.Equal(RequestStatus.Delivered, req.Status);

            var outboxTypes = await db.OutboxMessages.AsNoTracking().Select(m => m.Type).ToListAsync();
            Assert.Contains(AllocationEventTypes.AiRecommendationCreated, outboxTypes);
            Assert.Contains(AllocationEventTypes.AiDecisionMade, outboxTypes);
            Assert.Contains(AllocationEventTypes.AllocationCreated, outboxTypes);
            Assert.Contains(DispatchEventTypes.DispatchScheduled, outboxTypes);
            Assert.Contains(DispatchEventTypes.DispatchStatusChanged, outboxTypes);
            Assert.Contains(LogisticsEventTypes.InventoryChanged, outboxTypes);
            Assert.Contains(AllocationEventTypes.RequestStatusChanged, outboxTypes);

            var auditCount = await db.AuditEvents.CountAsync();
            Assert.True(auditCount >= 6);
        }
    }

    [Fact]
    public async Task SqlServer_FailedTransactionRollback_LeavesZeroOrphanedAuditOrOutboxRows()
    {
        var data = await SeedScenarioAsync(wh1Qty: 50m, wh2Qty: 0m);
        int auditBefore, outboxBefore;
        await using (var db = CreateDbContext())
        {
            auditBefore  = await db.AuditEvents.CountAsync();
            outboxBefore = await db.OutboxMessages.CountAsync();
        }

        using (var s = CreateServiceScope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                s.Db.ExecuteInTransactionAsync(async ct =>
                {
                    await s.InventoryService.ReserveStockInTransactionAsync(data.InvItem1.Id, 20m, null, data.LogisticsMgr.Id, ct);
                    await s.Db.SaveChangesAsync(ct);
                    throw new InvalidOperationException("Simulated mid-transaction failure after SaveChanges!");
                }));
        }

        await using (var verifyDb = CreateDbContext())
        {
            var item = await verifyDb.InventoryItems.AsNoTracking().SingleAsync(i => i.Id == data.InvItem1.Id);
            Assert.Equal(0m, item.QuantityReserved);
            Assert.Equal(50m, item.QuantityAvailable);
            Assert.Equal(auditBefore, await verifyDb.AuditEvents.CountAsync());
            Assert.Equal(outboxBefore, await verifyDb.OutboxMessages.CountAsync());
        }
    }

    [Fact]
    public async Task SqlServer_RealRowVersionStaleToken_RejectsWith409OnAdjustAndDelete()
    {
        var data = await SeedScenarioAsync(wh1Qty: 50m, wh2Qty: 0m);

        byte[] staleRv;
        await using (var db = CreateDbContext())
        {
            staleRv = (await db.InventoryItems.AsNoTracking().SingleAsync(x => x.Id == data.InvItem1.Id)).RowVersion;
        }

        // Valid adjustment mutates real SQL Server rowversion
        using (var s1 = CreateServiceScope())
        {
            await s1.InventoryService.AdjustStockAsync(
                data.InvItem1.Id,
                new StockAdjustmentRequest { QuantityDelta = -50m, Reason = "Cleared", RowVersion = staleRv },
                data.LogisticsMgr.Id, data.LogisticsMgr.Role);
        }

        // Using staleRv again MUST throw 409 Conflict on both AdjustStockAsync and DeleteAsync
        using (var s2 = CreateServiceScope())
        {
            var adjEx = await Assert.ThrowsAsync<AppException>(() =>
                s2.InventoryService.AdjustStockAsync(
                    data.InvItem1.Id,
                    new StockAdjustmentRequest { QuantityDelta = 10m, Reason = "Stale", RowVersion = staleRv },
                    data.LogisticsMgr.Id, data.LogisticsMgr.Role));
            Assert.Equal(409, adjEx.StatusCode);

            var delEx = await Assert.ThrowsAsync<AppException>(() =>
                s2.InventoryService.DeleteAsync(
                    data.InvItem1.Id, data.LogisticsMgr.Id, data.LogisticsMgr.Role, expectedRowVersion: staleRv));
            Assert.Equal(409, delEx.StatusCode);

            // Fresh RowVersion succeeds in deleting zero-stock item
            var fresh = await s2.InventoryService.GetByIdAsync(data.InvItem1.Id);
            await s2.InventoryService.DeleteAsync(
                data.InvItem1.Id, data.LogisticsMgr.Id, data.LogisticsMgr.Role, expectedRowVersion: fresh.RowVersion);
        }

        await using var verifyDb = CreateDbContext();
        Assert.Null(await verifyDb.InventoryItems.AsNoTracking().FirstOrDefaultAsync(x => x.Id == data.InvItem1.Id));
    }
}
