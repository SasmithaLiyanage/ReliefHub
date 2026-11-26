using Moq;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.DTOs.Shelters;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Application.Strategies;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using Xunit;

namespace ReliefHub.Tests;

public class ShelterServiceTests
{
    private readonly Mock<IShelterRepository> _shelters = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IModuleDContextRepository> _contextRepo = new();
    private readonly Mock<IAiRecommendationRepository> _recommendations = new();
    private readonly Mock<IMapService> _mapService = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<IDomainEventPublisher> _events = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    private readonly User _shelterAdmin = new()
    {
        Id = Guid.NewGuid(),
        Email = "shelter_admin@reliefhub.org",
        FullName = "Amali Fernando",
        Role = UserRole.ShelterAdmin,
        IsActive = true
    };

    private ShelterService Sut(IShelterMatchingStrategy? strategy = null)
    {
        _users.Setup(u => u.GetByIdAsync(_shelterAdmin.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_shelterAdmin);

        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ShelterAllocationDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<ShelterAllocationDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ShelterDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<ShelterDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ShelterRecommendationResponseDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<ShelterRecommendationResponseDto>> fn, CancellationToken ct) => fn(ct));
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ShelterResourceRequestDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<ShelterResourceRequestDto>> fn, CancellationToken ct) => fn(ct));

        return new ShelterService(
            _shelters.Object,
            _users.Object,
            _contextRepo.Object,
            _recommendations.Object,
            strategy ?? new ShelterMatchingStrategy(),
            _mapService.Object,
            _audit.Object,
            _events.Object,
            _uow.Object);
    }

    [Fact]
    public async Task Allocate_OverAllocationUnderParallelCalls_PreventsExceedingCapacity()
    {
        var shelterId = Guid.NewGuid();
        var shelter = new Shelter
        {
            Id = shelterId,
            Name = "Kelaniya Relief Centre",
            Capacity = 10,
            CurrentOccupancy = 5,
            Status = ShelterStatus.Open,
            OrganisationId = Guid.NewGuid()
        };

        var gate = new SemaphoreSlim(1, 1);
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ShelterAllocationDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<CancellationToken, Task<ShelterAllocationDto>> fn, CancellationToken ct) =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    return await fn(ct);
                }
                finally
                {
                    gate.Release();
                }
            });

        _shelters.Setup(s => s.GetByIdAsync(shelterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shelter);
        _shelters.Setup(s => s.AddHouseholdProfileAsync(It.IsAny<HouseholdProfile>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _shelters.Setup(s => s.AddAllocationAsync(It.IsAny<ShelterAllocation>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var sut = Sut();
        // Reset custom locked ExecuteInTransactionAsync after Sut() setup
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ShelterAllocationDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<CancellationToken, Task<ShelterAllocationDto>> fn, CancellationToken ct) =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    return await fn(ct);
                }
                finally
                {
                    gate.Release();
                }
            });

        // 5 parallel calls each asking for 3 beds when only 5 beds remain -> at most 1 succeeds, 4 must fail with 409
        var tasks = Enumerable.Range(1, 5).Select(i => Task.Run(async () =>
        {
            try
            {
                await sut.AllocateAsync(
                    _shelterAdmin.Id,
                    shelterId,
                    new AllocateShelterRequest(HeadOfHousehold: $"Family {i}", PeopleCount: 3),
                    null);
                return (Success: true, StatusCode: 201);
            }
            catch (AppException ex)
            {
                return (Success: false, StatusCode: ex.StatusCode);
            }
        }));

        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(r => r.Success));
        Assert.Equal(4, results.Count(r => !r.Success && r.StatusCode == 409));
        Assert.Equal(8, shelter.CurrentOccupancy);
        Assert.True(shelter.CurrentOccupancy <= shelter.Capacity);
    }

    [Fact]
    public async Task Allocate_WhenDbConcurrencyConflictOccurs_Propagates409Conflict()
    {
        var shelterId = Guid.NewGuid();
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<ShelterAllocationDto>>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AppException(409, "Concurrency conflict: RowVersion mismatch."));

        var sut = new ShelterService(
            _shelters.Object, _users.Object, _contextRepo.Object, _recommendations.Object,
            new ShelterMatchingStrategy(), _mapService.Object, _audit.Object, _events.Object, _uow.Object);
        _users.Setup(u => u.GetByIdAsync(_shelterAdmin.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_shelterAdmin);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sut.AllocateAsync(_shelterAdmin.Id, shelterId, new AllocateShelterRequest(HeadOfHousehold: "Perera", PeopleCount: 2), null));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task CheckIn_And_CheckOut_UpdatesOccupancyStatusAndEnqueuesShelterOccupancyChanged()
    {
        var shelterId = Guid.NewGuid();
        var shelter = new Shelter
        {
            Id = shelterId,
            Name = "Kolonnawa Public Hall",
            Capacity = 10,
            CurrentOccupancy = 6,
            Status = ShelterStatus.Open,
            OrganisationId = Guid.NewGuid()
        };

        ShelterAllocation? savedAlloc = null;
        _shelters.Setup(s => s.GetByIdAsync(shelterId, It.IsAny<CancellationToken>())).ReturnsAsync(shelter);
        _shelters.Setup(s => s.GetFacilitiesAsync(shelterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ShelterFacility>());
        _shelters.Setup(s => s.AddHouseholdProfileAsync(It.IsAny<HouseholdProfile>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _shelters.Setup(s => s.AddAllocationAsync(It.IsAny<ShelterAllocation>(), It.IsAny<CancellationToken>()))
            .Callback<ShelterAllocation, CancellationToken>((a, _) => savedAlloc = a)
            .Returns(Task.CompletedTask);

        var sut = Sut();

        // Check in 4 -> reaches 10/10 -> Status becomes Full
        var afterCheckIn = await sut.CheckInAsync(
            _shelterAdmin.Id,
            shelterId,
            new CheckInShelterRequest(HeadOfHousehold: "Sunil Weerasinghe", PeopleCount: 4),
            "127.0.0.1");

        Assert.Equal(10, afterCheckIn.CurrentOccupancy);
        Assert.Equal(ShelterStatus.Full, afterCheckIn.Status);
        Assert.NotNull(savedAlloc);
        Assert.Equal(ShelterAllocationStatus.CheckedIn, savedAlloc!.Status);

        // Check out that allocation -> drops to 6/10 -> Status flips back to Open
        _shelters.Setup(s => s.GetAllocationByIdAsync(savedAlloc.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(savedAlloc);

        var afterCheckOut = await sut.CheckOutAsync(
            _shelterAdmin.Id,
            shelterId,
            new CheckOutShelterRequest(savedAlloc.Id),
            "127.0.0.1");

        Assert.Equal(6, afterCheckOut.CurrentOccupancy);
        Assert.Equal(ShelterStatus.Open, afterCheckOut.Status);
        Assert.Equal(ShelterAllocationStatus.CheckedOut, savedAlloc.Status);

        _events.Verify(
            e => e.PublishAsync(
                It.Is<IDomainEvent>(ev => ev.EventType == "ShelterOccupancyChanged"),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
        _audit.Verify(
            a => a.RecordAsync(
                _shelterAdmin.Id, It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
                false, "127.0.0.1", It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task Recommend_RanksByCapacityAccessibilityFacilitiesDistance_AndCreatesPendingAiRecommendation()
    {
        var reqId = Guid.NewGuid();
        var request = new AssistanceRequest
        {
            Id = reqId,
            ReferenceNumber = "REQ-2026-000999",
            Category = RequestCategory.Medical,
            HouseholdSize = 4,
            PeopleAffected = 4,
            Latitude = 6.9687m,
            Longitude = 79.9221m,
            Description = "Elderly wheelchair user requires medical shelter",
            SpecialNeedsJson = "[\"wheelchair\",\"medical\"]"
        };

        var idealShelter = new Shelter
        {
            Id = Guid.NewGuid(),
            Name = "Kelaniya Accessible Medical Shelter",
            Latitude = 6.9700m,
            Longitude = 79.9230m,
            Capacity = 100,
            CurrentOccupancy = 40,
            IsAccessible = true,
            Status = ShelterStatus.Open
        };
        var nonAccessibleShelter = new Shelter
        {
            Id = Guid.NewGuid(),
            Name = "Inaccessible Hall",
            Latitude = 6.9690m,
            Longitude = 79.9225m,
            Capacity = 100,
            CurrentOccupancy = 20,
            IsAccessible = false,
            Status = ShelterStatus.Open
        };
        var tooSmallShelter = new Shelter
        {
            Id = Guid.NewGuid(),
            Name = "Nearly Full Shelter",
            Latitude = 6.9688m,
            Longitude = 79.9222m,
            Capacity = 50,
            CurrentOccupancy = 48, // only 2 beds left < 4 needed
            IsAccessible = true,
            Status = ShelterStatus.Open
        };

        _contextRepo.Setup(c => c.GetRequestByIdAsync(reqId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _shelters.Setup(s => s.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { nonAccessibleShelter, tooSmallShelter, idealShelter });
        _shelters.Setup(s => s.GetFacilitiesForSheltersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new ShelterFacility { ShelterId = idealShelter.Id, Type = FacilityType.Medical, IsAvailable = true },
                new ShelterFacility { ShelterId = idealShelter.Id, Type = FacilityType.Wheelchair, IsAvailable = true },
                new ShelterFacility { ShelterId = idealShelter.Id, Type = FacilityType.Food, IsAvailable = true }
            });

        _mapService.Setup(m => m.GetRouteAsync(It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((decimal fLat, decimal fLng, decimal tLat, decimal tLng, CancellationToken _) =>
                new RouteResultDto(GeoDistance.CalculateKm(fLat, fLng, tLat, tLng), 5, "haversine_fallback", true));

        AiRecommendation? savedRec = null;
        _recommendations.Setup(r => r.AddAsync(It.IsAny<AiRecommendation>(), It.IsAny<CancellationToken>()))
            .Callback<AiRecommendation, CancellationToken>((rec, _) => savedRec = rec)
            .Returns(Task.CompletedTask);

        var res = await Sut().RecommendAsync(_shelterAdmin.Id, reqId, null);

        Assert.Equal(3, res.Matches.Count);
        Assert.Equal(idealShelter.Id, res.Matches[0].ShelterId);
        Assert.True(res.Matches[0].Constraints.Accessibility!.Met);
        Assert.True(res.Matches[0].Constraints.Capacity!.Met);
        Assert.False(res.Matches[2].Constraints.Capacity!.Met);

        Assert.NotNull(savedRec);
        Assert.Equal(AiRecommendationType.ShelterMatch, savedRec!.Type);
        Assert.Equal(RecommendationStatus.Pending, savedRec.Status);
        Assert.Equal(idealShelter.Id.ToString(), savedRec.SuggestedValue);

        _events.Verify(
            e => e.PublishAsync(It.Is<IDomainEvent>(ev => ev.EventType == "AiRecommendationCreated"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RequestExtraResources_CreatesPendingPartnerRequestAndEnqueuesEvent()
    {
        var orgId = Guid.NewGuid();
        var partnerId = Guid.NewGuid();
        var crisisId = Guid.NewGuid();
        var shelter = new Shelter
        {
            Id = Guid.NewGuid(),
            Name = "Wattala Community School",
            OrganisationId = orgId,
            CrisisEventId = crisisId,
            Capacity = 100,
            CurrentOccupancy = 98,
            Status = ShelterStatus.Open
        };

        _shelters.Setup(s => s.GetByIdAsync(shelter.Id, It.IsAny<CancellationToken>())).ReturnsAsync(shelter);
        _contextRepo.Setup(c => c.GetOrganisationByIdAsync(partnerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Organisation { Id = partnerId, Name = "Red Cross", IsActive = true });

        PartnerRequest? savedPartnerReq = null;
        _contextRepo.Setup(c => c.AddPartnerRequestAsync(It.IsAny<PartnerRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PartnerRequest, CancellationToken>((pr, _) => savedPartnerReq = pr)
            .Returns(Task.CompletedTask);

        var dto = await Sut().RequestExtraResourcesAsync(
            _shelterAdmin.Id,
            shelter.Id,
            new RequestExtraShelterResourcesRequest(partnerId, null, 200m, "Need 200 emergency blankets and cots"),
            null);

        Assert.NotNull(savedPartnerReq);
        Assert.Equal(PartnerRequestStatus.Pending, dto.Status);
        Assert.Equal(PartnerRequestType.ResourceRequest, dto.Type);
        Assert.Contains("Wattala Community School", dto.Description);
        _events.Verify(
            e => e.PublishAsync(It.Is<IDomainEvent>(ev => ev.EventType == "PartnerResourceRequested"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Allocate_UnauthorizedRole_Throws403InsideService()
    {
        var citizen = new User { Id = Guid.NewGuid(), Email = "c@x.lk", FullName = "Citizen", Role = UserRole.Citizen, IsActive = true };
        _users.Setup(u => u.GetByIdAsync(citizen.Id, It.IsAny<CancellationToken>())).ReturnsAsync(citizen);

        var sut = Sut();
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            sut.AllocateAsync(citizen.Id, Guid.NewGuid(), new AllocateShelterRequest(HeadOfHousehold: "Test", PeopleCount: 2), null));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task List_PublicCaller_ExcludesClosedAndPlannedSheltersAndRedactsContactInfo()
    {
        var openShelter = new Shelter { Id = Guid.NewGuid(), Name = "Open", Status = ShelterStatus.Open, Capacity = 100, CurrentOccupancy = 20, ContactPerson = "Malini", ContactPhone = "+94119999999" };
        var closedShelter = new Shelter { Id = Guid.NewGuid(), Name = "Closed", Status = ShelterStatus.Closed, Capacity = 100, CurrentOccupancy = 0 };
        var plannedShelter = new Shelter { Id = Guid.NewGuid(), Name = "Planned", Status = ShelterStatus.Planned, Capacity = 100, CurrentOccupancy = 0 };

        _shelters.Setup(s => s.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { openShelter, closedShelter, plannedShelter });
        _shelters.Setup(s => s.GetFacilitiesForSheltersAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ShelterFacility>());

        var res = await Sut().ListAsync(new ShelterFilterQuery(), isAuthenticated: false);

        Assert.Single(res.Items);
        Assert.Equal("Open", res.Items[0].Name);
        Assert.Equal(string.Empty, res.Items[0].ContactPhone);
        Assert.Equal("Relief Operations Desk", res.Items[0].ContactPerson);
    }
}
