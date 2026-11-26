using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using ReliefHub.Application.Interfaces;
using ReliefHub.Application.Services;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Services;
using Xunit;

namespace ReliefHub.Tests;

public class MapServiceTests
{
    private readonly Mock<IRouteCacheRepository> _routeCache = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;
        public int CallCount { get; private set; }

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(_handler(request));
        }
    }

    private ResilientMapService CreateSut(HttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler);
        return new ResilientMapService(
            httpClient,
            _routeCache.Object,
            _uow.Object,
            Options.Create(new MapsOptions()),
            NullLogger<ResilientMapService>.Instance);
    }

    [Fact]
    public async Task GetRoute_WhenProviderIsDown_FallsBackToHaversineWithoutThrowing()
    {
        _routeCache.Setup(c => c.GetValidAsync(
                It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(),
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RouteCache?)null);

        var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("OSRM unreachable"));
        var sut = CreateSut(handler);

        // Colombo Fort (6.9271, 79.8612) -> Kelaniya (6.9687, 79.9221)
        var route = await sut.GetRouteAsync(6.9271m, 79.8612m, 6.9687m, 79.9221m);

        Assert.True(route.IsFallback);
        Assert.False(route.FromCache);
        Assert.Equal("haversine_fallback", route.Provider);
        Assert.InRange(route.DistanceKm, 7m, 10m);
        Assert.True(route.DurationMinutes > 0);
    }

    [Fact]
    public async Task GetRoute_WhenCacheHit_ReturnsCachedRouteWithoutCallingProvider()
    {
        _routeCache.Setup(c => c.GetValidAsync(
                6.9271m, 79.8612m, 6.9687m, 79.9221m,
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RouteCache
            {
                DistanceKm = 9.4m,
                DurationMinutes = 22,
                Provider = "osrm",
                ExpiresAtUtc = DateTime.UtcNow.AddHours(12)
            });

        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("Should not call HTTP when cached"));
        var sut = CreateSut(handler);

        var route = await sut.GetRouteAsync(6.9271m, 79.8612m, 6.9687m, 79.9221m);

        Assert.True(route.FromCache);
        Assert.False(route.IsFallback);
        Assert.Equal(9.4m, route.DistanceKm);
        Assert.Equal(22, route.DurationMinutes);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task GetRoute_WhenOsrmSucceeds_ReturnsRouteAndWritesRouteCache()
    {
        _routeCache.Setup(c => c.GetValidAsync(
                It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(),
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RouteCache?)null);

        RouteCache? saved = null;
        _routeCache.Setup(c => c.AddAsync(It.IsAny<RouteCache>(), It.IsAny<CancellationToken>()))
            .Callback<RouteCache, CancellationToken>((r, _) => saved = r)
            .Returns(Task.CompletedTask);

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"routes\":[{\"distance\":9400,\"duration\":1320}]}", Encoding.UTF8, "application/json")
        });

        var route = await CreateSut(handler).GetRouteAsync(6.9271m, 79.8612m, 6.9687m, 79.9221m);

        Assert.False(route.IsFallback);
        Assert.Equal("osrm", route.Provider);
        Assert.Equal(9.4m, route.DistanceKm);
        Assert.Equal(22, route.DurationMinutes);
        Assert.NotNull(saved);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Geocode_WhenNominatimReturns503_FallsBackToSriLankaLookup()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var loc = await CreateSut(handler).GeocodeAsync("Kelaniya, Gampaha");

        Assert.NotNull(loc);
        Assert.Equal("Gampaha", loc!.District);
        Assert.Equal(6.9687m, loc.Lat);
    }

    [Fact]
    public async Task GetCoverage_ComputesRequestsVsShelterCapacityPerOperationalArea()
    {
        var crisisId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var contextRepo = new Mock<IModuleDContextRepository>();
        var shelterRepo = new Mock<IShelterRepository>();

        contextRepo.Setup(c => c.ListOperationalAreasAsync(crisisId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new OperationalArea { Id = areaId, CrisisEventId = crisisId, Name = "Kelaniya", CenterLatitude = 6.9687m, CenterLongitude = 79.9221m, RadiusKm = 12m }
            });
        contextRepo.Setup(c => c.ListRequestsAsync(crisisId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new AssistanceRequest { OperationalAreaId = areaId, Status = RequestStatus.Submitted, Priority = Priority.Critical, HouseholdSize = 6 },
                new AssistanceRequest { OperationalAreaId = areaId, Status = RequestStatus.Approved, Priority = Priority.High, HouseholdSize = 4 },
                new AssistanceRequest { OperationalAreaId = areaId, Status = RequestStatus.Closed, Priority = Priority.Low, HouseholdSize = 5 }
            });
        shelterRepo.Setup(s => s.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new Shelter { OperationalAreaId = areaId, Status = ShelterStatus.Open, Capacity = 20, CurrentOccupancy = 15 },
                new Shelter { OperationalAreaId = areaId, Status = ShelterStatus.Closed, Capacity = 100, CurrentOccupancy = 0 }
            });

        var svc = new MapCoverageService(contextRepo.Object, shelterRepo.Object);
        var coverage = await svc.GetCoverageAsync(crisisId);

        var item = Assert.Single(coverage);
        Assert.Equal(3, item.TotalRequests);
        Assert.Equal(2, item.OpenRequests);
        Assert.Equal(1, item.CriticalRequests);
        Assert.Equal(10, item.PeopleAffectedOpenRequests);
        Assert.Equal(1, item.ShelterCount); // excludes Closed shelter
        Assert.Equal(5, item.AvailableShelterCapacity);
        Assert.Equal(0.5m, item.CapacityCoverageRatio);
        Assert.Equal(5, item.CapacityGap);
    }
}
