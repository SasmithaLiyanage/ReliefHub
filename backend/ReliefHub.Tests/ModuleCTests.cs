using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using ReliefHub.Application;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services.Logistics;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure;
using ReliefHub.Infrastructure.Services;
using Xunit;

namespace ReliefHub.Tests;

public class ModuleCTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly User _coordinator = new()
    {
        Id       = Guid.NewGuid(),
        Email    = "coordinator@reliefhub.org",
        FullName = "Nadeesha Perera",
        Role     = UserRole.EmergencyCoordinator,
        IsActive = true
    };

    private readonly User _resourceManager = new()
    {
        Id       = Guid.NewGuid(),
        Email    = "logistics@reliefhub.org",
        FullName = "Kasun Bandara",
        Role     = UserRole.ResourceManager,
        IsActive = true
    };

    private readonly User _partnerOfficerNoOrg = new()
    {
        Id             = Guid.NewGuid(),
        Email          = "unassigned_partner@reliefhub.org",
        FullName       = "Unassigned Officer",
        Role           = UserRole.PartnerOfficer,
        OrganisationId = null,
        IsActive       = true
    };

    // =========================================================================
    //  1. Phase 4 DI Registration & Configuration Binding Tests
    // =========================================================================

    [Fact]
    public void AddApplication_WithConfiguredLogisticsWeightsAndRepos_ResolvesAllModuleCServices()
    {
        var configData = new Dictionary<string, string?>
        {
            ["Logistics:AllocationWeights:PriorityWeight"]          = "0.40",
            ["Logistics:AllocationWeights:DistanceWeight"]          = "0.20",
            ["Logistics:AllocationWeights:StockAvailabilityWeight"] = "0.15",
            ["Logistics:AllocationWeights:PerishabilityWeight"]     = "0.10",
            ["Logistics:AllocationWeights:WarehouseCapacityWeight"] = "0.05",
            ["Logistics:AllocationWeights:VulnerabilityWeight"]     = "0.10",
            ["Logistics:AllocationWeights:MaxDistanceKm"]           = "75.0",
        };

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();

        var scoringOpts = new AllocationScoringOptions();
        config.GetSection(AllocationScoringOptions.SectionName).Bind(scoringOpts);
        services.AddSingleton(scoringOpts.ToWeights());

        // Mock infrastructure dependencies (full Infrastructure DI runs under ReliefHub.Api host SDK)
        services.AddScoped(_ => new Mock<ILogisticsContextRepository>().Object);
        services.AddScoped(_ => new Mock<IResourceTypeRepository>().Object);
        services.AddScoped(_ => new Mock<IWarehouseRepository>().Object);
        services.AddScoped(_ => new Mock<IInventoryRepository>().Object);
        services.AddScoped(_ => new Mock<IResourceAllocationRepository>().Object);
        services.AddScoped(_ => new Mock<IDispatchRecordRepository>().Object);
        services.AddScoped(_ => new Mock<IPartnerRequestRepository>().Object);
        services.AddScoped(_ => new Mock<IAssistanceRequestRepository>().Object);
        services.AddScoped(_ => new Mock<IRequestHistoryRepository>().Object);
        services.AddScoped(_ => new Mock<IAiRecommendationRepository>().Object);
        services.AddScoped(_ => new Mock<IHumanDecisionRepository>().Object);
        services.AddScoped(_ => new Mock<IUserRepository>().Object);
        services.AddScoped(_ => new Mock<IMapService>().Object);
        services.AddScoped(_ => new Mock<IUnitOfWork>().Object);
        services.AddScoped(_ => new Mock<IAuditService>().Object);
        services.AddScoped(_ => new Mock<IOutbox>().Object);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
        });

        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        var weights = sp.GetRequiredService<AllocationScoringWeights>();
        Assert.Equal(0.40m, weights.PriorityWeight);
        Assert.Equal(75.0m, weights.MaxDistanceKm);

        Assert.NotNull(sp.GetRequiredService<IAllocationStrategy>());
        Assert.NotNull(sp.GetRequiredService<ShortageResolver>());
        Assert.NotNull(sp.GetRequiredService<IResourceTypeService>());
        Assert.NotNull(sp.GetRequiredService<IWarehouseService>());
        Assert.NotNull(sp.GetRequiredService<IInventoryService>());
        Assert.NotNull(sp.GetRequiredService<IAllocationService>());
        Assert.NotNull(sp.GetRequiredService<IDispatchService>());
        Assert.NotNull(sp.GetRequiredService<IPartnerRequestService>());
        Assert.NotNull(sp.GetRequiredService<ILogisticsSummaryService>());
    }

    // =========================================================================
    //  2. ShortageResolver Multi-Warehouse & Determinism Test
    // =========================================================================

    [Fact]
    public void ShortageResolver_WorkedExample100UnitsTwoWarehousesRequests100And60_AllocatesPriorityFirstWithoutDoubleCounting()
    {
        var strategy = new MultiConstraintAllocationStrategy();
        var resolver = new ShortageResolver(strategy);

        var rt = new ResourceType { Id = Guid.NewGuid(), Name = "Rice", Category = ResourceCategory.Food, Unit = "kg" };
        var wh1 = new Warehouse { Id = Guid.NewGuid(), Name = "Peliyagoda", IsActive = true, Latitude = 6.96m, Longitude = 79.88m };
        var wh2 = new Warehouse { Id = Guid.NewGuid(), Name = "Colombo 09", IsActive = true, Latitude = 6.93m, Longitude = 79.86m };

        var item1 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh1.Id, QuantityTotal = 60m, QuantityReserved = 0m };
        var item2 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh2.Id, QuantityTotal = 40m, QuantityReserved = 0m };

        var reqHigh = new AssistanceRequest { Id = Guid.NewGuid(), ReferenceNumber = "RH-001", Priority = Priority.Critical, PriorityScore = 95m, CreatedAtUtc = DateTime.UtcNow.AddMinutes(-10) };
        var reqLow  = new AssistanceRequest { Id = Guid.NewGuid(), ReferenceNumber = "RH-002", Priority = Priority.High, PriorityScore = 70m, CreatedAtUtc = DateTime.UtcNow };

        var candidatesHigh = new[]
        {
            new WarehouseCandidateStock(wh1, item1, rt, 3.0m, 10, 0),
            new WarehouseCandidateStock(wh2, item2, rt, 6.0m, 15, 0)
        };
        var candidatesLow = new[]
        {
            new WarehouseCandidateStock(wh1, item1, rt, 4.0m, 12, 0),
            new WarehouseCandidateStock(wh2, item2, rt, 5.0m, 14, 0)
        };

        var result = resolver.Resolve(rt.Id, rt.Name, new[]
        {
            new ShortageResolverRequest { RequestId = reqLow.Id,  RequestedQuantity = 60m,  PriorityScore = 70m, ReferenceLabel = "RH-002", CandidateDepots = candidatesLow,  AssistanceRequest = reqLow  },
            new ShortageResolverRequest { RequestId = reqHigh.Id, RequestedQuantity = 100m, PriorityScore = 95m, ReferenceLabel = "RH-001", CandidateDepots = candidatesHigh, AssistanceRequest = reqHigh },
        });

        Assert.Equal(100m, result.TotalAvailableStock);
        Assert.Equal(160m, result.TotalDemandRequested);
        Assert.Equal(100m, result.TotalAllocated);
        Assert.Equal(60m, result.TotalShortage);

        Assert.Equal(reqHigh.Id, result.Outcomes[0].RequestId);
        Assert.Equal(100m, result.Outcomes[0].AllocatedQuantity);
        Assert.Equal(0m, result.Outcomes[0].UnmetQuantity);
        Assert.Equal(2, result.Outcomes[0].AllocationSegments.Count);
        Assert.Empty(result.Outcomes[0].ProposedAlternatives);

        Assert.Equal(reqLow.Id, result.Outcomes[1].RequestId);
        Assert.Equal(0m, result.Outcomes[1].AllocatedQuantity);
        Assert.Equal(60m, result.Outcomes[1].UnmetQuantity);
        Assert.NotEmpty(result.Outcomes[1].ProposedAlternatives);
        Assert.DoesNotContain(result.Outcomes[1].ProposedAlternatives,
            a => string.Equals(a.AlternativeType, "PartialAllocation", StringComparison.OrdinalIgnoreCase));
    }

    // =========================================================================
    //  3. Partial Delivery Guard, Outbox Integration & Failed Dispatch Recovery
    // =========================================================================

    [Fact]
    public async Task AllocationService_PartialDelivery_DoesNotMarkRequestDeliveredUntilRequiredQuantityFulfilled()
    {
        var crisisId = Guid.NewGuid();
        var rt       = new ResourceType { Id = Guid.NewGuid(), Name = "Drinking Water", Category = ResourceCategory.Water, Unit = "litre" };
        var wh1      = new Warehouse { Id = Guid.NewGuid(), Name = "Peliyagoda", IsActive = true, CrisisEventId = crisisId, Latitude = 6.96m, Longitude = 79.88m };
        var wh2      = new Warehouse { Id = Guid.NewGuid(), Name = "Colombo 09", IsActive = true, CrisisEventId = crisisId, Latitude = 6.93m, Longitude = 79.86m };

        var item1 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh1.Id, CrisisEventId = crisisId, QuantityTotal = 60m, QuantityReserved = 60m };
        var item2 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh2.Id, CrisisEventId = crisisId, QuantityTotal = 40m, QuantityReserved = 40m };

        var req = new AssistanceRequest
        {
            Id              = Guid.NewGuid(),
            ReferenceNumber = "RH-2026-101",
            CrisisEventId   = crisisId,
            Status          = RequestStatus.Dispatched,
            Priority        = Priority.High,
            PriorityScore   = 72m
        };

        var rec = new AiRecommendation
        {
            Id        = Guid.NewGuid(),
            Type      = AiRecommendationType.ResourceMatch,
            Status    = RecommendationStatus.Approved,
            RequestId = req.Id,
            OutputJson = JsonSerializer.Serialize(new
            {
                RequestId         = req.Id,
                ResourceTypeId    = rt.Id,
                Unit              = "litre",
                RequestedQuantity = 100m,
                HasShortage       = true,
                RankedMatches     = Array.Empty<object>(),
                Alternatives      = Array.Empty<object>()
            }, JsonOptions)
        };

        var alloc1 = new ResourceAllocation
        {
            Id                 = Guid.NewGuid(),
            RequestId          = req.Id,
            InventoryItemId    = item1.Id,
            Quantity           = 60m,
            Status             = AllocationStatus.Dispatched,
            AiRecommendationId = rec.Id
        };

        var allocationsStore = new List<ResourceAllocation> { alloc1 };

        var allocRepo    = new Mock<IResourceAllocationRepository>();
        var invRepo      = new Mock<IInventoryRepository>();
        var whRepo       = new Mock<IWarehouseRepository>();
        var rtRepo       = new Mock<IResourceTypeRepository>();
        var dispatchRepo = new Mock<IDispatchRecordRepository>();
        var ctxRepo      = new Mock<ILogisticsContextRepository>();
        var reqRepo      = new Mock<IAssistanceRequestRepository>();
        var histRepo     = new Mock<IRequestHistoryRepository>();
        var aiRepo       = new Mock<IAiRecommendationRepository>();
        var decRepo      = new Mock<IHumanDecisionRepository>();
        var userRepo     = new Mock<IUserRepository>();
        var invService   = new Mock<IInventoryService>();
        var mapService   = new Mock<IMapService>();
        var uow          = new Mock<IUnitOfWork>();
        var audit        = new Mock<IAuditService>();
        var outbox       = new Mock<IOutbox>();

        userRepo.Setup(u => u.GetByIdAsync(_resourceManager.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_resourceManager);
        reqRepo.Setup(r => r.GetByIdAsync(req.Id, It.IsAny<CancellationToken>())).ReturnsAsync(req);
        allocRepo.Setup(a => a.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => allocationsStore.FirstOrDefault(x => x.Id == id));
        allocRepo.Setup(a => a.GetByRequestIdAsync(req.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => allocationsStore.ToList());
        invRepo.Setup(i => i.GetByIdAsync(item1.Id, It.IsAny<CancellationToken>())).ReturnsAsync(item1);
        invRepo.Setup(i => i.GetByIdAsync(item2.Id, It.IsAny<CancellationToken>())).ReturnsAsync(item2);
        rtRepo.Setup(r => r.GetByIdAsync(rt.Id, It.IsAny<CancellationToken>())).ReturnsAsync(rt);
        aiRepo.Setup(a => a.ListAsync(req.Id, null, AiRecommendationType.ResourceMatch, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AiRecommendation> { rec });

        invService.Setup(s => s.ConsumeStockInTransactionAsync(It.IsAny<Guid>(), It.IsAny<decimal>(), It.IsAny<byte[]?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, decimal qty, byte[]? _, Guid? _, CancellationToken _) =>
                new InventoryItemDto(id, rt.Id, rt.Name, rt.Category.ToString(), rt.Unit, rt.IsPerishable, wh1.Id, wh1.Name, null, null, null, 0m, 0m, 0m, 0m, false, null, Array.Empty<byte>()));

        var service = new AllocationService(
            allocRepo.Object, invRepo.Object, whRepo.Object, rtRepo.Object, dispatchRepo.Object,
            ctxRepo.Object, reqRepo.Object, histRepo.Object, aiRepo.Object, decRepo.Object,
            userRepo.Object, invService.Object, new MultiConstraintAllocationStrategy(),
            new ShortageResolver(new MultiConstraintAllocationStrategy()), mapService.Object,
            uow.Object, audit.Object, outbox.Object);

        // Deliver partial allocation (60 of 100): Request MUST NOT become Delivered!
        await service.TransitionStatusInTransactionAsync(alloc1.Id, AllocationStatus.Delivered, "Delivered 60L", _resourceManager.Id);

        Assert.Equal(AllocationStatus.Delivered, alloc1.Status);
        Assert.NotEqual(RequestStatus.Delivered, req.Status);
        outbox.Verify(o => o.EnqueueAsync(
            AllocationEventTypes.AllocationStatusChanged,
            It.IsAny<object>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);

        // Now deliver second warehouse segment (40 of 100): Request NOW fulfills 100/100 -> Delivered!
        var alloc2 = new ResourceAllocation
        {
            Id                 = Guid.NewGuid(),
            RequestId          = req.Id,
            InventoryItemId    = item2.Id,
            Quantity           = 40m,
            Status             = AllocationStatus.Dispatched,
            AiRecommendationId = rec.Id
        };
        allocationsStore.Add(alloc2);

        await service.TransitionStatusInTransactionAsync(alloc2.Id, AllocationStatus.Delivered, "Delivered final 40L", _resourceManager.Id);

        Assert.Equal(RequestStatus.Delivered, req.Status);
        outbox.Verify(o => o.EnqueueAsync(
            AllocationEventTypes.RequestStatusChanged,
            It.IsAny<object>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DispatchService_FailedDispatch_AllowsRecoveryDispatchWithoutBlockingOnHistoricalFailedRow()
    {
        var allocId = Guid.NewGuid();
        var reqId   = Guid.NewGuid();
        var itemId  = Guid.NewGuid();

        var alloc = new ResourceAllocation
        {
            Id              = allocId,
            RequestId       = reqId,
            InventoryItemId = itemId,
            Quantity        = 25m,
            Status          = AllocationStatus.Allocated
        };

        var req = new AssistanceRequest
        {
            Id              = reqId,
            ReferenceNumber = "RH-2026-205",
            Status          = RequestStatus.Escalated,
            Priority        = Priority.Medium,
            Latitude        = 6.95m,
            Longitude       = 79.90m
        };

        var item = new InventoryItem { Id = itemId, WarehouseId = Guid.NewGuid() };
        var wh   = new Warehouse { Id = item.WarehouseId, Name = "Colombo 09", IsActive = true, Latitude = 6.93m, Longitude = 79.86m };

        var priorFailedDispatch = new DispatchRecord
        {
            Id                   = Guid.NewGuid(),
            ResourceAllocationId = allocId,
            VehicleDescription   = "Old Truck",
            DriverName           = "Driver A",
            DriverPhone          = "+94770000001",
            Status               = DispatchStatus.Failed
        };

        var dispatchRepo = new Mock<IDispatchRecordRepository>();
        var allocRepo    = new Mock<IResourceAllocationRepository>();
        var reqRepo      = new Mock<IAssistanceRequestRepository>();
        var invRepo      = new Mock<IInventoryRepository>();
        var whRepo       = new Mock<IWarehouseRepository>();
        var allocSvc     = new Mock<IAllocationService>();
        var ctxRepo      = new Mock<ILogisticsContextRepository>();
        var mapSvc       = new Mock<IMapService>();
        var userRepo     = new Mock<IUserRepository>();
        var uow          = new Mock<IUnitOfWork>();
        var audit        = new Mock<IAuditService>();
        var outbox       = new Mock<IOutbox>();

        userRepo.Setup(u => u.GetByIdAsync(_resourceManager.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_resourceManager);
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<DispatchRecordDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<DispatchRecordDto>> fn, CancellationToken ct) => fn(ct));
        allocRepo.Setup(a => a.GetByIdAsync(allocId, It.IsAny<CancellationToken>())).ReturnsAsync(alloc);
        reqRepo.Setup(r => r.GetByIdAsync(reqId, It.IsAny<CancellationToken>())).ReturnsAsync(req);
        invRepo.Setup(i => i.GetByIdAsync(itemId, It.IsAny<CancellationToken>())).ReturnsAsync(item);
        whRepo.Setup(w => w.GetByIdAsync(wh.Id, It.IsAny<CancellationToken>())).ReturnsAsync(wh);
        dispatchRepo.Setup(d => d.GetByAllocationIdAsync(allocId, It.IsAny<CancellationToken>())).ReturnsAsync(priorFailedDispatch);
        mapSvc.Setup(m => m.GetRouteAsync(It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RouteResultDto(5.2m, 14, "osrm", false));

        var service = new DispatchService(
            dispatchRepo.Object, allocRepo.Object, reqRepo.Object, invRepo.Object, whRepo.Object,
            allocSvc.Object, ctxRepo.Object, mapSvc.Object, userRepo.Object, uow.Object, audit.Object, outbox.Object);

        var created = await service.CreateAsync(new CreateDispatchRequest
        {
            ResourceAllocationId = allocId,
            VehicleDescription   = "WP CAA-8194 (DMC Van)",
            DriverName           = "Kasun Jayawardena",
            DriverPhone          = "+94714567823"
        }, _resourceManager.Id, _resourceManager.Role);

        Assert.Equal(DispatchStatus.Scheduled, created.Status);
        outbox.Verify(o => o.EnqueueAsync(
            DispatchEventTypes.DispatchScheduled,
            It.IsAny<object>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // =========================================================================
    //  4. LogisticsSummaryService Live Post-Partial-Approval Shortage Alerts
    // =========================================================================

    [Fact]
    public async Task LogisticsSummaryService_ApprovedPartialAllocation_StillReportsUnresolvedDeficit()
    {
        var crisisId = Guid.NewGuid();
        var rtId     = Guid.NewGuid();
        var itemId   = Guid.NewGuid();
        var reqId    = Guid.NewGuid();

        var rt  = new ResourceType { Id = rtId, Name = "Rice", Category = ResourceCategory.Food, Unit = "kg" };
        var req = new AssistanceRequest { Id = reqId, CrisisEventId = crisisId, Status = RequestStatus.Allocated };
        var approvedRec = new AiRecommendation
        {
            Id           = Guid.NewGuid(),
            Type         = AiRecommendationType.ResourceMatch,
            Status       = RecommendationStatus.Approved,
            RequestId    = reqId,
            CreatedAtUtc = DateTime.UtcNow,
            OutputJson   = JsonSerializer.Serialize(new
            {
                RequestId         = reqId,
                ResourceTypeId    = rtId,
                Unit              = "kg",
                RequestedQuantity = 100m,
                HasShortage       = true,
                RankedMatches     = Array.Empty<object>(),
                Alternatives      = Array.Empty<object>()
            }, JsonOptions)
        };

        var whRepo    = new Mock<IWarehouseRepository>();
        var rtRepo    = new Mock<IResourceTypeRepository>();
        var invRepo   = new Mock<IInventoryRepository>();
        var allocRepo = new Mock<IResourceAllocationRepository>();
        var dispRepo  = new Mock<IDispatchRecordRepository>();
        var reqRepo   = new Mock<IAssistanceRequestRepository>();
        var ctxRepo   = new Mock<ILogisticsContextRepository>();

        whRepo.Setup(w => w.CountAsync(crisisId, true, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        whRepo.Setup(w => w.GetActiveDepotsAsync(crisisId, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Warehouse>());
        rtRepo.Setup(r => r.ListAsync(null, null, null, 1, 1, null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<ResourceType>(), 1));
        rtRepo.Setup(r => r.GetByIdAsync(rtId, It.IsAny<CancellationToken>())).ReturnsAsync(rt);
        invRepo.Setup(i => i.GetUnitAwareSummaryBreakdownAsync(crisisId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<(Guid, ResourceCategory, string, int, decimal, decimal, int)>());
        invRepo.Setup(i => i.GetByIdAsync(itemId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InventoryItem { Id = itemId, ResourceTypeId = rtId });
        allocRepo.Setup(a => a.GetStatusCountsAsync(crisisId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<AllocationStatus, int>());
        allocRepo.Setup(a => a.GetByRequestIdAsync(reqId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ResourceAllocation>
            {
                new() { Id = Guid.NewGuid(), RequestId = reqId, InventoryItemId = itemId, Quantity = 60m, Status = AllocationStatus.Allocated }
            });
        dispRepo.Setup(d => d.GetStatusCountsAsync(crisisId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<DispatchStatus, int>());
        reqRepo.Setup(r => r.GetByIdAsync(reqId, It.IsAny<CancellationToken>())).ReturnsAsync(req);
        ctxRepo.Setup(c => c.GetActiveResourceMatchRecommendationsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AiRecommendation> { approvedRec });

        var summaryService = new LogisticsSummaryService(
            whRepo.Object, rtRepo.Object, invRepo.Object, allocRepo.Object, dispRepo.Object, reqRepo.Object, ctxRepo.Object);

        var summary = await summaryService.GetSummaryAsync(crisisId);

        Assert.Equal(1, summary.ActiveShortagesCount);
        Assert.Single(summary.RecentShortageAlerts);
        Assert.Equal(40m, summary.RecentShortageAlerts[0].DeficitQuantity);
    }

    // =========================================================================
    //  5. PartnerRequestService Authorization Guard for Unassigned PartnerOfficer
    // =========================================================================

    [Fact]
    public async Task PartnerRequestService_PartnerOfficerWithoutOrganisation_CannotRespondToOtherOrgRequest()
    {
        var pr = new PartnerRequest
        {
            Id                       = Guid.NewGuid(),
            RequestingOrganisationId = Guid.NewGuid(),
            PartnerOrganisationId    = Guid.NewGuid(),
            Status                   = PartnerRequestStatus.Pending
        };

        var partnerRepo = new Mock<IPartnerRequestRepository>();
        var rtRepo      = new Mock<IResourceTypeRepository>();
        var reqRepo     = new Mock<IAssistanceRequestRepository>();
        var allocRepo   = new Mock<IResourceAllocationRepository>();
        var ctxRepo     = new Mock<ILogisticsContextRepository>();
        var userRepo    = new Mock<IUserRepository>();
        var uow         = new Mock<IUnitOfWork>();
        var audit       = new Mock<IAuditService>();
        var outbox      = new Mock<IOutbox>();

        userRepo.Setup(u => u.GetByIdAsync(_partnerOfficerNoOrg.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_partnerOfficerNoOrg);
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<PartnerRequestDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<PartnerRequestDto>> fn, CancellationToken ct) => fn(ct));
        partnerRepo.Setup(p => p.GetByIdAsync(pr.Id, It.IsAny<CancellationToken>())).ReturnsAsync(pr);

        var service = new PartnerRequestService(
            partnerRepo.Object, rtRepo.Object, reqRepo.Object, allocRepo.Object,
            ctxRepo.Object, userRepo.Object, uow.Object, audit.Object, outbox.Object);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            service.RespondAsync(
                pr.Id,
                new RespondPartnerRequestInput { Status = PartnerRequestStatus.Accepted },
                _partnerOfficerNoOrg.Id,
                UserRole.PartnerOfficer));

        Assert.Equal(403, ex.StatusCode);
    }

    // =========================================================================
    //  6. MultiConstraintAllocationStrategy Unit Tests
    // =========================================================================

    [Fact]
    public void MultiConstraintAllocationStrategy_ConfigurableWeights_FlipsWinnerDeterministically()
    {
        var strategy = new MultiConstraintAllocationStrategy();
        var rt = new ResourceType { Id = Guid.NewGuid(), Name = "Medical Kits", Category = ResourceCategory.Medicine, Unit = "box", IsPerishable = false };

        // Near warehouse has small stock (20/100); far warehouse has full stock (100/100)
        var whNear = new Warehouse { Id = Guid.NewGuid(), Name = "Near Depot", IsActive = true };
        var whFar  = new Warehouse { Id = Guid.NewGuid(), Name = "Far Depot", IsActive = true };
        var itemNear = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = whNear.Id, QuantityTotal = 20m, QuantityReserved = 0m };
        var itemFar  = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = whFar.Id, QuantityTotal = 100m, QuantityReserved = 0m };

        var req = new AssistanceRequest { Id = Guid.NewGuid(), ReferenceNumber = "REQ-W1", Priority = Priority.High, PriorityScore = 75m };
        var hh  = new HouseholdProfile { Id = Guid.NewGuid(), HasElderly = true, HasChildren = true, HasDisabledMember = false };

        var candidates = new[]
        {
            new WarehouseCandidateStock(whNear, itemNear, rt, DistanceKm: 2m,  EstimatedDeliveryMinutes: 8,  ActiveAllocationsCount: 1),
            new WarehouseCandidateStock(whFar,  itemFar,  rt, DistanceKm: 40m, EstimatedDeliveryMinutes: 60, ActiveAllocationsCount: 1),
        };

        // Distance-heavy weights -> Near Depot wins
        var distanceFocused = new AllocationScoringWeights
        {
            PriorityWeight = 0.05m, DistanceWeight = 0.80m, StockAvailabilityWeight = 0.05m,
            PerishabilityWeight = 0.05m, WarehouseCapacityWeight = 0.03m, VulnerabilityWeight = 0.02m, MaxDistanceKm = 50m
        };

        var resDist = strategy.EvaluateAllocations(new AllocationRequestEvaluationContext(req, hh, 100m, candidates, distanceFocused));
        Assert.Equal(whNear.Id, resDist.RankedCandidates[0].WarehouseId);
        Assert.Contains("Near Depot", resDist.RankedCandidates[0].Rationale);

        // Stock-heavy weights -> Far Depot wins
        var stockFocused = new AllocationScoringWeights
        {
            PriorityWeight = 0.05m, DistanceWeight = 0.05m, StockAvailabilityWeight = 0.80m,
            PerishabilityWeight = 0.05m, WarehouseCapacityWeight = 0.03m, VulnerabilityWeight = 0.02m, MaxDistanceKm = 50m
        };

        var resStock = strategy.EvaluateAllocations(new AllocationRequestEvaluationContext(req, hh, 100m, candidates, stockFocused));
        Assert.Equal(whFar.Id, resStock.RankedCandidates[0].WarehouseId);
        Assert.True(resStock.TotalAllocatableAcrossCandidates >= 100m);
        Assert.False(resStock.IsShortage);
    }

    [Fact]
    public void MultiConstraintAllocationStrategy_VulnerabilityAndInvalidOrEmptyInputs_BehaveSafely()
    {
        var strategy = new MultiConstraintAllocationStrategy();
        var rt = new ResourceType { Id = Guid.NewGuid(), Name = "Rice", Category = ResourceCategory.Food, Unit = "kg" };
        var wh = new Warehouse { Id = Guid.NewGuid(), Name = "Central", IsActive = true };
        var item = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh.Id, QuantityTotal = 50m, QuantityReserved = 0m };
        var req = new AssistanceRequest { Id = Guid.NewGuid(), ReferenceNumber = "REQ-V1", Priority = Priority.Medium };

        // Invalid quantity -> empty shortage
        var invalidRes = strategy.EvaluateAllocations(new AllocationRequestEvaluationContext(
            req, null, 0m, new[] { new WarehouseCandidateStock(wh, item, rt, 5m, 15, 0) }, new AllocationScoringWeights()));
        Assert.True(invalidRes.IsShortage);
        Assert.Empty(invalidRes.RankedCandidates);

        // Empty candidates -> empty shortage
        var emptyRes = strategy.EvaluateAllocations(new AllocationRequestEvaluationContext(
            req, null, 25m, Array.Empty<WarehouseCandidateStock>(), new AllocationScoringWeights()));
        Assert.True(emptyRes.IsShortage);
        Assert.Empty(emptyRes.RankedCandidates);

        // Missing HouseholdProfile defaults neutrally; vulnerable household scores strictly higher
        var noHh = strategy.EvaluateAllocations(new AllocationRequestEvaluationContext(
            req, null, 25m, new[] { new WarehouseCandidateStock(wh, item, rt, 5m, 15, 0) }, new AllocationScoringWeights()));
        var vulnerableHh = strategy.EvaluateAllocations(new AllocationRequestEvaluationContext(
            req,
            new HouseholdProfile { HasElderly = true, HasChildren = true, HasDisabledMember = true },
            25m,
            new[] { new WarehouseCandidateStock(wh, item, rt, 5m, 15, 0) },
            new AllocationScoringWeights()));

        Assert.True(vulnerableHh.RankedCandidates[0].TotalScore > noHh.RankedCandidates[0].TotalScore);

        // Zero-sum custom weights fall back cleanly without divide-by-zero
        var zeroWeights = new AllocationScoringWeights
        {
            PriorityWeight = 0m, DistanceWeight = 0m, StockAvailabilityWeight = 0m,
            PerishabilityWeight = 0m, WarehouseCapacityWeight = 0m, VulnerabilityWeight = 0m, MaxDistanceKm = 50m
        };
        var fallbackRes = strategy.EvaluateAllocations(new AllocationRequestEvaluationContext(
            req, null, 25m, new[] { new WarehouseCandidateStock(wh, item, rt, 5m, 15, 0) }, zeroWeights));
        Assert.True(fallbackRes.RankedCandidates[0].TotalScore > 0m);
    }

    // =========================================================================
    //  7. ShortageResolver Extended Edge Cases (3 Competing Requests, Ties, Dedup)
    // =========================================================================

    [Fact]
    public void ShortageResolver_ThreeCompetingRequestsEqualTiesAndDuplicateCandidates_DeterministicNoOverAllocation()
    {
        var resolver = new ShortageResolver(new MultiConstraintAllocationStrategy());
        var rt = new ResourceType { Id = Guid.NewGuid(), Name = "Water", Category = ResourceCategory.Water, Unit = "litre" };
        var wh1 = new Warehouse { Id = Guid.NewGuid(), Name = "Depot A", IsActive = true };
        var wh2 = new Warehouse { Id = Guid.NewGuid(), Name = "Depot B", IsActive = true };

        // 120 units total across 2 warehouses (70 + 50)
        var item1 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh1.Id, QuantityTotal = 70m, QuantityReserved = 0m };
        var item2 = new InventoryItem { Id = Guid.NewGuid(), ResourceTypeId = rt.Id, WarehouseId = wh2.Id, QuantityTotal = 50m, QuantityReserved = 0m };

        var r1 = new AssistanceRequest { Id = Guid.NewGuid(), ReferenceNumber = "REQ-A", Priority = Priority.Critical, PriorityScore = 95m };
        var r2 = new AssistanceRequest { Id = Guid.NewGuid(), ReferenceNumber = "REQ-B", Priority = Priority.High,     PriorityScore = 75m };
        var r3 = new AssistanceRequest { Id = Guid.NewGuid(), ReferenceNumber = "REQ-C", Priority = Priority.High,     PriorityScore = 75m }; // Tie with REQ-B

        // Intentionally supply duplicate item1 in candidate list & reverse input order
        var candidates = new[]
        {
            new WarehouseCandidateStock(wh1, item1, rt, 2m, 5, 0),
            new WarehouseCandidateStock(wh1, item1, rt, 2m, 5, 0), // Duplicate candidate
            new WarehouseCandidateStock(wh2, item2, rt, 8m, 20, 0),
        };

        var result = resolver.Resolve(rt.Id, rt.Name, new[]
        {
            new ShortageResolverRequest { RequestId = r3.Id, RequestedQuantity = 60m, PriorityScore = 75m, ReferenceLabel = "REQ-C", CandidateDepots = candidates, AssistanceRequest = r3 },
            new ShortageResolverRequest { RequestId = r2.Id, RequestedQuantity = 50m, PriorityScore = 75m, ReferenceLabel = "REQ-B", CandidateDepots = candidates, AssistanceRequest = r2 },
            new ShortageResolverRequest { RequestId = r1.Id, RequestedQuantity = 90m, PriorityScore = 95m, ReferenceLabel = "REQ-A", CandidateDepots = candidates, AssistanceRequest = r1 },
            new ShortageResolverRequest { RequestId = r1.Id, RequestedQuantity = 90m, PriorityScore = 95m, ReferenceLabel = "REQ-A", CandidateDepots = candidates, AssistanceRequest = r1 }, // Duplicate request
        });

        Assert.Equal(3, result.TotalRequestsProcessed);
        Assert.Equal(120m, result.TotalAvailableStock);
        Assert.Equal(200m, result.TotalDemandRequested);
        Assert.Equal(120m, result.TotalAllocated);
        Assert.Equal(80m, result.TotalShortage);

        // REQ-A (score 95) gets full 90 (70 from Depot A + 20 from Depot B)
        Assert.Equal(r1.Id, result.Outcomes[0].RequestId);
        Assert.Equal(90m, result.Outcomes[0].AllocatedQuantity);

        // Tie between REQ-B and REQ-C: deterministic lexicographic order -> REQ-B gets remaining 30 (partial, unmet 20)
        Assert.Equal(r2.Id, result.Outcomes[1].RequestId);
        Assert.Equal(30m, result.Outcomes[1].AllocatedQuantity);
        Assert.Equal(20m, result.Outcomes[1].UnmetQuantity);
        Assert.True(result.Outcomes[1].IsPartial);
        Assert.Contains(result.Outcomes[1].ProposedAlternatives, a => a.AlternativeType == "PartnerRequest");

        // REQ-C gets 0 (unmet 60) and receives NO phantom warehouse alternatives (ledger exhausted)
        Assert.Equal(r3.Id, result.Outcomes[2].RequestId);
        Assert.Equal(0m, result.Outcomes[2].AllocatedQuantity);
        Assert.Equal(60m, result.Outcomes[2].UnmetQuantity);
        Assert.DoesNotContain(result.Outcomes[2].ProposedAlternatives, a => a.AlternativeType == "OtherWarehouse");
        Assert.Contains(result.Outcomes[2].ProposedAlternatives, a => a.AlternativeType == "PartnerRequest");
    }

    // =========================================================================
    //  8. InventoryService Concurrency Retry, Alerts, Invariants & Safe Delete
    // =========================================================================

    [Fact]
    public async Task InventoryService_BoundedRetryReserve_LowStockAlerts_AndDeleteGuards()
    {
        var rtId = Guid.NewGuid();
        var whId = Guid.NewGuid();
        var rt   = new ResourceType { Id = rtId, Name = "Blankets", Category = ResourceCategory.Blankets, Unit = "pcs" };
        var wh   = new Warehouse { Id = whId, Name = "Gampaha Hub", IsActive = true };

        var rv1 = new byte[] { 1, 0, 0, 0, 0, 0, 0, 1 };
        var rv2 = new byte[] { 1, 0, 0, 0, 0, 0, 0, 2 };
        var item = new InventoryItem
        {
            Id = Guid.NewGuid(), ResourceTypeId = rtId, WarehouseId = whId,
            QuantityTotal = 50m, QuantityReserved = 0m, ReorderLevel = 20m, RowVersion = rv1
        };

        var invRepo   = new Mock<IInventoryRepository>();
        var rtRepo    = new Mock<IResourceTypeRepository>();
        var whRepo    = new Mock<IWarehouseRepository>();
        var allocRepo = new Mock<IResourceAllocationRepository>();
        var ctxRepo   = new Mock<ILogisticsContextRepository>();
        var userRepo  = new Mock<IUserRepository>();
        var uow       = new Mock<IUnitOfWork>();
        var audit     = new Mock<IAuditService>();
        var outbox    = new Mock<IOutbox>();

        userRepo.Setup(u => u.GetByIdAsync(_resourceManager.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_resourceManager);
        rtRepo.Setup(r => r.GetByIdAsync(rtId, It.IsAny<CancellationToken>())).ReturnsAsync(rt);
        whRepo.Setup(w => w.GetByIdAsync(whId, It.IsAny<CancellationToken>())).ReturnsAsync(wh);
        invRepo.Setup(i => i.GetByIdAsync(item.Id, It.IsAny<CancellationToken>())).ReturnsAsync(item);

        int txAttempts = 0;
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<InventoryItemDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<CancellationToken, Task<InventoryItemDto>> fn, CancellationToken ct) =>
            {
                txAttempts++;
                var res = await fn(ct);
                if (txAttempts == 1)
                {
                    item.RowVersion = rv2;
                    throw new AppException(409, "Concurrency conflict: simulated DB RowVersion mismatch.");
                }
                return res;
            });

        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task> fn, CancellationToken ct) => fn(ct));

        invRepo.Setup(i => i.TryReserveStockAsync(item.Id, 35m, It.IsAny<byte[]>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var service = new InventoryService(
            invRepo.Object, rtRepo.Object, whRepo.Object, allocRepo.Object,
            ctxRepo.Object, userRepo.Object, uow.Object, audit.Object, outbox.Object);

        // Reserving 35 out of 50 leaves 15 (<= ReorderLevel 20) -> succeeds on retry 2 & triggers LowStockAlert
        var dto = await service.ReserveStockAsync(item.Id, 35m, maxRetries: 3);
        Assert.Equal(2, txAttempts);
        Assert.Equal(15m, dto.QuantityAvailable);
        Assert.True(dto.IsLowStock);

        ctxRepo.Verify(c => c.ResetTrackingAsync(It.IsAny<CancellationToken>()), Times.Once);
        outbox.Verify(o => o.EnqueueAsync(LogisticsEventTypes.LowStockAlert, It.IsAny<object>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);

        // Over-reservation -> 409 Conflict
        var overEx = await Assert.ThrowsAsync<AppException>(() => service.ReserveStockAsync(item.Id, 51m));
        Assert.Equal(409, overEx.StatusCode);

        // Delete with remaining stock -> 409 Conflict
        var delStockEx = await Assert.ThrowsAsync<AppException>(() =>
            service.DeleteAsync(item.Id, _resourceManager.Id, _resourceManager.Role));
        Assert.Equal(409, delStockEx.StatusCode);

        // Delete with zero stock + stale RowVersion -> 409 Conflict
        item.QuantityTotal = 0m;
        item.QuantityReserved = 0m;
        var delRvEx = await Assert.ThrowsAsync<AppException>(() =>
            service.DeleteAsync(item.Id, _resourceManager.Id, _resourceManager.Role, expectedRowVersion: rv1));
        Assert.Equal(409, delRvEx.StatusCode);

        // Delete with zero stock + existing allocation dependency -> 409 Conflict
        allocRepo.Setup(a => a.GetByInventoryItemIdAsync(item.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ResourceAllocation> { new() { Id = Guid.NewGuid(), Status = AllocationStatus.Delivered } });
        var delDepEx = await Assert.ThrowsAsync<AppException>(() =>
            service.DeleteAsync(item.Id, _resourceManager.Id, _resourceManager.Role, expectedRowVersion: rv2));
        Assert.Equal(409, delDepEx.StatusCode);
    }

    // =========================================================================
    //  9. HITL Governance, Critical Action Auth, Bypass & Direct Status Guards
    // =========================================================================

    [Fact]
    public async Task AllocationService_HitlSecurityGuards_PreventUnauthorizedCriticalActionsDuplicateDecisionsAndBypass()
    {
        var reqId  = Guid.NewGuid();
        var rtId   = Guid.NewGuid();
        var whId   = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var recId  = Guid.NewGuid();

        var rt   = new ResourceType { Id = rtId, Name = "Medicine", Category = ResourceCategory.Medicine, Unit = "box" };
        var wh   = new Warehouse { Id = whId, Name = "Colombo Central", IsActive = true };
        var item = new InventoryItem { Id = itemId, ResourceTypeId = rtId, WarehouseId = whId, QuantityTotal = 100m, QuantityReserved = 0m, RowVersion = new byte[] { 1 } };

        var criticalReq = new AssistanceRequest
        {
            Id = reqId, ReferenceNumber = "REQ-CRIT-01",
            Priority = Priority.Critical, DeclaredPriority = Priority.Critical, PriorityScore = 95m,
            Status = RequestStatus.Approved
        };

        var pendingRec = new AiRecommendation
        {
            Id = recId, Type = AiRecommendationType.ResourceMatch, Status = RecommendationStatus.Pending,
            RequestId = reqId, TargetEntityId = reqId,
            OutputJson = JsonSerializer.Serialize(new
            {
                RequestId = reqId, ResourceTypeId = rtId, Unit = "box", RequestedQuantity = 40m, HasShortage = false,
                RankedMatches = new[] { new RankedResourceMatchDto(itemId, rt.Name, whId, wh.Name, 100m, 40m, 5m, 15, 92m, new ConstraintBreakdownDto(new ConstraintValueDto(5m, true, "5km")), "Top match", "box") },
                Alternatives = Array.Empty<ShortageAlternativeDto>()
            }, JsonOptions)
        };

        var allocRepo    = new Mock<IResourceAllocationRepository>();
        var invRepo      = new Mock<IInventoryRepository>();
        var whRepo       = new Mock<IWarehouseRepository>();
        var rtRepo       = new Mock<IResourceTypeRepository>();
        var dispatchRepo = new Mock<IDispatchRecordRepository>();
        var ctxRepo      = new Mock<ILogisticsContextRepository>();
        var reqRepo      = new Mock<IAssistanceRequestRepository>();
        var histRepo     = new Mock<IRequestHistoryRepository>();
        var aiRepo       = new Mock<IAiRecommendationRepository>();
        var decRepo      = new Mock<IHumanDecisionRepository>();
        var userRepo     = new Mock<IUserRepository>();
        var invService   = new Mock<IInventoryService>();
        var mapService   = new Mock<IMapService>();
        var uow          = new Mock<IUnitOfWork>();
        var audit        = new Mock<IAuditService>();
        var outbox       = new Mock<IOutbox>();

        userRepo.Setup(u => u.GetByIdAsync(_resourceManager.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_resourceManager);
        userRepo.Setup(u => u.GetByIdAsync(_coordinator.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_coordinator);
        reqRepo.Setup(r => r.GetByIdAsync(reqId, It.IsAny<CancellationToken>())).ReturnsAsync(criticalReq);
        aiRepo.Setup(a => a.GetByIdAsync(recId, It.IsAny<CancellationToken>())).ReturnsAsync(pendingRec);
        rtRepo.Setup(r => r.GetByIdAsync(rtId, It.IsAny<CancellationToken>())).ReturnsAsync(rt);
        whRepo.Setup(w => w.GetByIdAsync(whId, It.IsAny<CancellationToken>())).ReturnsAsync(wh);
        whRepo.Setup(w => w.GetActiveDepotsAsync(It.IsAny<Guid?>(), It.IsAny<CancellationToken>())).ReturnsAsync(new List<Warehouse> { wh });
        invRepo.Setup(i => i.GetByIdAsync(itemId, It.IsAny<CancellationToken>())).ReturnsAsync(item);
        invRepo.Setup(i => i.GetAvailableStockByResourceTypeAsync(rtId, It.IsAny<Guid?>(), It.IsAny<CancellationToken>())).ReturnsAsync(new List<InventoryItem> { item });
        allocRepo.Setup(a => a.GetByRequestIdAsync(reqId, It.IsAny<CancellationToken>())).ReturnsAsync(new List<ResourceAllocation>());
        ctxRepo.Setup(c => c.HasPendingResourceRecommendationAsync(reqId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        ctxRepo.Setup(c => c.TryClaimPendingRecommendationAsync(recId, It.IsAny<RecommendationStatus>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<AllocationProposalResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<AllocationProposalResultDto>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<AllocationApprovalResultDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<AllocationApprovalResultDto>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ResourceAllocationDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<ResourceAllocationDto>> fn, CancellationToken ct) => fn(ct));

        var service = new AllocationService(
            allocRepo.Object, invRepo.Object, whRepo.Object, rtRepo.Object, dispatchRepo.Object,
            ctxRepo.Object, reqRepo.Object, histRepo.Object, aiRepo.Object, decRepo.Object,
            userRepo.Object, invService.Object, new MultiConstraintAllocationStrategy(),
            new ShortageResolver(new MultiConstraintAllocationStrategy()), mapService.Object,
            uow.Object, audit.Object, outbox.Object);

        // 1. ProposeAsync NEVER reserves inventory
        var proposal = await service.ProposeAsync(
            new ProposeAllocationRequest { RequestId = reqId, ResourceTypeId = rtId, RequestedQuantity = 40m, Unit = "box" },
            _resourceManager.Id, _resourceManager.Role);
        Assert.NotNull(proposal.AiRecommendationId);
        invService.Verify(s => s.ReserveStockInTransactionAsync(It.IsAny<Guid>(), It.IsAny<decimal>(), It.IsAny<byte[]?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);

        // 2. ResourceManager CANNOT approve or reject Critical request -> 403 Forbidden
        var critApproveEx = await Assert.ThrowsAsync<AppException>(() => service.DecideRecommendationAsync(
            recId, new ApproveAllocationRecommendationRequest { Decision = DecisionType.Approve }, _resourceManager.Id, _resourceManager.Role));
        Assert.Equal(403, critApproveEx.StatusCode);

        var critRejectEx = await Assert.ThrowsAsync<AppException>(() => service.DecideRecommendationAsync(
            recId, new ApproveAllocationRecommendationRequest { Decision = DecisionType.Reject }, _resourceManager.Id, _resourceManager.Role));
        Assert.Equal(403, critRejectEx.StatusCode);

        // 3. Direct allocation cannot bypass pending HITL recommendation -> 409 Conflict (tested with coordinator)
        var bypassEx = await Assert.ThrowsAsync<AppException>(() => service.CreateDirectAllocationAsync(
            new CreateAllocationRequest { ResourceId = itemId, Quantity = 40m, RequestId = reqId },
            _coordinator.Id, _coordinator.Role));
        Assert.Equal(409, bypassEx.StatusCode);

        // 4. Reject recommendation -> NEVER reserves stock
        var rejectOutcome = await service.DecideRecommendationAsync(
            recId, new ApproveAllocationRecommendationRequest { Decision = DecisionType.Reject, Reason = "Wrong depot" },
            _coordinator.Id, _coordinator.Role);
        Assert.Equal(RecommendationStatus.Rejected, rejectOutcome.RecommendationStatus);
        invService.Verify(s => s.ReserveStockInTransactionAsync(It.IsAny<Guid>(), It.IsAny<decimal>(), It.IsAny<byte[]?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);

        // 5. Repeated decision on already decided recommendation -> 409 Conflict
        var dupDecisionEx = await Assert.ThrowsAsync<AppException>(() => service.DecideRecommendationAsync(
            recId, new ApproveAllocationRecommendationRequest { Decision = DecisionType.Approve },
            _coordinator.Id, _coordinator.Role));
        Assert.Equal(409, dupDecisionEx.StatusCode);

        // 6. Direct UpdateStatusAsync cannot bypass Dispatch workflow to mark Dispatched or Delivered -> 409 Conflict
        var directDispatchEx = await Assert.ThrowsAsync<AppException>(() => service.UpdateStatusAsync(
            Guid.NewGuid(), new UpdateAllocationStatusRequest { Status = "Dispatched" }, _coordinator.Id, _coordinator.Role));
        Assert.Equal(409, directDispatchEx.StatusCode);
    }

    // =========================================================================
    //  10. Dispatch Lifecycle, Invalid Transitions, Failed Partial Sync & Mixed-Unit Summary
    // =========================================================================

    [Fact]
    public async Task DispatchService_LifecycleTransitionsAndInvalidStates_EnforcedCorrectly()
    {
        var dispId  = Guid.NewGuid();
        var allocId = Guid.NewGuid();
        var dispatch = new DispatchRecord
        {
            Id = dispId, ResourceAllocationId = allocId,
            VehicleDescription = "Truck 1", DriverName = "Sunil", DriverPhone = "+94771112223",
            Status = DispatchStatus.Scheduled
        };

        var dispatchRepo = new Mock<IDispatchRecordRepository>();
        var allocRepo    = new Mock<IResourceAllocationRepository>();
        var reqRepo      = new Mock<IAssistanceRequestRepository>();
        var invRepo      = new Mock<IInventoryRepository>();
        var whRepo       = new Mock<IWarehouseRepository>();
        var allocSvc     = new Mock<IAllocationService>();
        var ctxRepo      = new Mock<ILogisticsContextRepository>();
        var mapSvc       = new Mock<IMapService>();
        var userRepo     = new Mock<IUserRepository>();
        var uow          = new Mock<IUnitOfWork>();
        var audit        = new Mock<IAuditService>();
        var outbox       = new Mock<IOutbox>();

        userRepo.Setup(u => u.GetByIdAsync(_resourceManager.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_resourceManager);
        dispatchRepo.Setup(d => d.GetByIdAsync(dispId, It.IsAny<CancellationToken>())).ReturnsAsync(dispatch);
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<DispatchRecordDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<DispatchRecordDto>> fn, CancellationToken ct) => fn(ct));

        var service = new DispatchService(
            dispatchRepo.Object, allocRepo.Object, reqRepo.Object, invRepo.Object, whRepo.Object,
            allocSvc.Object, ctxRepo.Object, mapSvc.Object, userRepo.Object, uow.Object, audit.Object, outbox.Object);

        // Invalid Scheduled -> Delivered jump rejected with 409
        var skipEx = await Assert.ThrowsAsync<AppException>(() => service.UpdateStatusAsync(
            dispId, new UpdateDispatchStatusRequest { Status = DispatchStatus.Delivered }, _resourceManager.Id, _resourceManager.Role));
        Assert.Equal(409, skipEx.StatusCode);

        // Valid Scheduled -> InTransit
        var inTransit = await service.UpdateStatusAsync(
            dispId, new UpdateDispatchStatusRequest { Status = DispatchStatus.InTransit }, _resourceManager.Id, _resourceManager.Role);
        Assert.Equal(DispatchStatus.InTransit, inTransit.Status);
        allocSvc.Verify(a => a.TransitionStatusInTransactionAsync(allocId, AllocationStatus.Dispatched, It.IsAny<string?>(), _resourceManager.Id, It.IsAny<CancellationToken>()), Times.Once);

        // Valid InTransit -> Delivered consumes stock once
        var delivered = await service.UpdateStatusAsync(
            dispId, new UpdateDispatchStatusRequest { Status = DispatchStatus.Delivered }, _resourceManager.Id, _resourceManager.Role);
        Assert.Equal(DispatchStatus.Delivered, delivered.Status);
        allocSvc.Verify(a => a.TransitionStatusInTransactionAsync(allocId, AllocationStatus.Delivered, It.IsAny<string?>(), _resourceManager.Id, It.IsAny<CancellationToken>()), Times.Once);

        // Terminal Delivered -> Failed rejected with 409
        var termEx = await Assert.ThrowsAsync<AppException>(() => service.UpdateStatusAsync(
            dispId, new UpdateDispatchStatusRequest { Status = DispatchStatus.Failed }, _resourceManager.Id, _resourceManager.Role));
        Assert.Equal(409, termEx.StatusCode);
    }

    [Fact]
    public async Task LogisticsSummaryService_MixedUnits_DoesNotSumIncompatibleUnits()
    {
        var whId = Guid.NewGuid();
        var whRepo    = new Mock<IWarehouseRepository>();
        var rtRepo    = new Mock<IResourceTypeRepository>();
        var invRepo   = new Mock<IInventoryRepository>();
        var allocRepo = new Mock<IResourceAllocationRepository>();
        var dispRepo  = new Mock<IDispatchRecordRepository>();
        var reqRepo   = new Mock<IAssistanceRequestRepository>();
        var ctxRepo   = new Mock<ILogisticsContextRepository>();

        whRepo.Setup(w => w.CountAsync(null, true, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        whRepo.Setup(w => w.GetActiveDepotsAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Warehouse> { new() { Id = whId, Name = "Central Depot", District = "Colombo", IsActive = true } });
        rtRepo.Setup(r => r.ListAsync(null, null, null, 1, 1, null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<ResourceType>(), 2));
        invRepo.Setup(i => i.GetUnitAwareSummaryBreakdownAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<(Guid, ResourceCategory, string, int, decimal, decimal, int)>
            {
                (whId, ResourceCategory.Food,  "kg",    2, 500m, 100m, 0),
                (whId, ResourceCategory.Water, "litre", 1, 1000m, 250m, 1)
            });
        allocRepo.Setup(a => a.GetStatusCountsAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<AllocationStatus, int> { [AllocationStatus.Allocated] = 3 });
        dispRepo.Setup(d => d.GetStatusCountsAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<DispatchStatus, int> { [DispatchStatus.Scheduled] = 1, [DispatchStatus.InTransit] = 2 });
        ctxRepo.Setup(c => c.GetActiveResourceMatchRecommendationsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AiRecommendation>());

        var service = new LogisticsSummaryService(
            whRepo.Object, rtRepo.Object, invRepo.Object, allocRepo.Object, dispRepo.Object, reqRepo.Object, ctxRepo.Object);

        var summary = await service.GetSummaryAsync(null);

        Assert.True(summary.HasMixedUnits);
        Assert.Equal(0m, summary.TotalStockQuantity); // Never sums kg + litre into scalar
        Assert.NotNull(summary.UnitBreakdowns);
        Assert.Equal(2, summary.UnitBreakdowns!.Count);
        Assert.Equal(3, summary.PendingDispatchesCount);
        Assert.Equal(1, summary.LowStockCount);
    }

    [Fact]
    public async Task ResourceTypeAndWarehouseServices_ValidationDuplicatesAndSafeDeactivation_Enforced()
    {
        var orgId = Guid.NewGuid();
        var rtRepo  = new Mock<IResourceTypeRepository>();
        var whRepo  = new Mock<IWarehouseRepository>();
        var invRepo = new Mock<IInventoryRepository>();
        var allocRepo = new Mock<IResourceAllocationRepository>();
        var ctxRepo = new Mock<ILogisticsContextRepository>();
        var userRepo = new Mock<IUserRepository>();
        var uow     = new Mock<IUnitOfWork>();
        var audit   = new Mock<IAuditService>();
        var outbox  = new Mock<IOutbox>();

        userRepo.Setup(u => u.GetByIdAsync(_resourceManager.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_resourceManager);
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ResourceTypeDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<ResourceTypeDto>> fn, CancellationToken ct) => fn(ct));
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task> fn, CancellationToken ct) => fn(ct));

        rtRepo.Setup(r => r.GetByNameAsync("Rice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResourceType { Id = Guid.NewGuid(), Name = "Rice", Unit = "kg", Category = ResourceCategory.Food });

        var rtSvc = new ResourceTypeService(rtRepo.Object, invRepo.Object, userRepo.Object, uow.Object, audit.Object, outbox.Object);

        // Duplicate resource type name -> 409 Conflict
        var dupRtEx = await Assert.ThrowsAsync<AppException>(() =>
            rtSvc.CreateAsync(new CreateResourceTypeRequest { Name = "Rice", Category = ResourceCategory.Food, Unit = "kg" },
                _resourceManager.Id, _resourceManager.Role));
        Assert.Equal(409, dupRtEx.StatusCode);

        // Unsafe warehouse deactivation when stock remains -> 409 Conflict
        var whId = Guid.NewGuid();
        whRepo.Setup(w => w.GetByIdAsync(whId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Warehouse { Id = whId, Name = "Central", OrganisationId = orgId, IsActive = true });
        allocRepo.Setup(a => a.GetActiveAllocationsCountAsync(whId, It.IsAny<CancellationToken>())).ReturnsAsync(0);
        invRepo.Setup(i => i.GetWarehouseAggregateAsync(whId, null, It.IsAny<CancellationToken>())).ReturnsAsync((1, 25m, 0m));

        var whSvc = new WarehouseService(whRepo.Object, invRepo.Object, allocRepo.Object, ctxRepo.Object, userRepo.Object, uow.Object, audit.Object, outbox.Object);
        var whDeactEx = await Assert.ThrowsAsync<AppException>(() =>
            whSvc.DeactivateAsync(whId, _resourceManager.Id, _resourceManager.Role));
        Assert.Equal(409, whDeactEx.StatusCode);
    }

    [Fact]
    public async Task PartnerRequestService_StrictRoleAndOrganisationOwnership_EnforcedAcrossListGetAndCreate()
    {
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        var orgC = Guid.NewGuid();

        var officerA = new User { Id = Guid.NewGuid(), FullName = "Officer A", Role = UserRole.PartnerOfficer, OrganisationId = orgA, IsActive = true };
        var sysAdmin = new User { Id = Guid.NewGuid(), FullName = "Admin",     Role = UserRole.SystemAdmin,    OrganisationId = orgA, IsActive = true };

        var unrelatedPr = new PartnerRequest
        {
            Id = Guid.NewGuid(), RequestingOrganisationId = orgB, PartnerOrganisationId = orgC,
            Type = PartnerRequestType.Coordination, Description = "Secret Org B-C", Status = PartnerRequestStatus.Pending
        };

        var partnerRepo = new Mock<IPartnerRequestRepository>();
        var rtRepo      = new Mock<IResourceTypeRepository>();
        var reqRepo     = new Mock<IAssistanceRequestRepository>();
        var allocRepo   = new Mock<IResourceAllocationRepository>();
        var ctxRepo     = new Mock<ILogisticsContextRepository>();
        var userRepo    = new Mock<IUserRepository>();
        var uow         = new Mock<IUnitOfWork>();
        var audit       = new Mock<IAuditService>();
        var outbox      = new Mock<IOutbox>();

        userRepo.Setup(u => u.GetByIdAsync(officerA.Id, It.IsAny<CancellationToken>())).ReturnsAsync(officerA);
        userRepo.Setup(u => u.GetByIdAsync(sysAdmin.Id, It.IsAny<CancellationToken>())).ReturnsAsync(sysAdmin);
        partnerRepo.Setup(p => p.GetByIdAsync(unrelatedPr.Id, It.IsAny<CancellationToken>())).ReturnsAsync(unrelatedPr);
        partnerRepo.Setup(p => p.ListAsync(
                It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<PartnerRequestType?>(),
                It.IsAny<PartnerRequestStatus?>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>(), orgA))
            .ReturnsAsync((new List<PartnerRequest>(), 0));

        var service = new PartnerRequestService(
            partnerRepo.Object, rtRepo.Object, reqRepo.Object, allocRepo.Object,
            ctxRepo.Object, userRepo.Object, uow.Object, audit.Object, outbox.Object);

        // SystemAdmin blocked on Module C PartnerRequest endpoints (restricted to PartnerOfficer & EmergencyCoordinator)
        var adminEx = await Assert.ThrowsAsync<AppException>(() =>
            service.ListAsync(new PartnerRequestFilterParams(), sysAdmin.Id, UserRole.SystemAdmin));
        Assert.Equal(403, adminEx.StatusCode);

        // Officer A cannot read Org B <-> Org C partner request
        var getEx = await Assert.ThrowsAsync<AppException>(() =>
            service.GetByIdAsync(unrelatedPr.Id, officerA.Id, UserRole.PartnerOfficer));
        Assert.Equal(403, getEx.StatusCode);

        // Officer A listing filters strictly by involvedOrganisationId = orgA
        await service.ListAsync(new PartnerRequestFilterParams(), officerA.Id, UserRole.PartnerOfficer);
        partnerRepo.Verify(p => p.ListAsync(
            null, null, null, null, null, null, 1, 50, null, false, It.IsAny<CancellationToken>(), orgA), Times.Once);

        // Officer A cannot create outgoing request on behalf of Org B
        var spoofEx = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(
            new CreatePartnerRequestInput { FromOrganisationId = orgB, ToOrganisationId = orgC, CrisisEventId = Guid.NewGuid(), Type = PartnerRequestType.Coordination, Description = "Spoofed" },
            officerA.Id, UserRole.PartnerOfficer));
        Assert.Equal(403, spoofEx.StatusCode);
    }

    [Fact]
    public void Infrastructure_CompositeAiProvider_ResolvesWithoutCircularDependency()
    {
        var services = new ServiceCollection();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ai:Endpoint"] = "https://example.com/ai",
            ["Ai:ApiKey"] = "test-key"
        }).Build();

        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddInfrastructure(config);

        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        var aiProvider = scope.ServiceProvider.GetService<IAiProvider>();
        Assert.NotNull(aiProvider);
        Assert.IsType<CompositeAiProvider>(aiProvider);
    }
}
