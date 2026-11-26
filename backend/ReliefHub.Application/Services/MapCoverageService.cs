using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

/// <summary>
/// Application service computing geographic service areas and operational area coverage
/// (requests vs shelter capacity).
/// </summary>
public class MapCoverageService : IMapCoverageService
{
    private readonly IModuleDContextRepository _contextRepo;
    private readonly IShelterRepository _shelters;

    public MapCoverageService(IModuleDContextRepository contextRepo, IShelterRepository shelters)
    {
        _contextRepo = contextRepo;
        _shelters = shelters;
    }

    public async Task<IReadOnlyList<ServiceAreaDto>> GetServiceAreasAsync(Guid? crisisEventId, CancellationToken ct = default)
    {
        var areas = await _contextRepo.ListServiceAreasAsync(crisisEventId, ct);
        return areas.Select(a => new ServiceAreaDto(
            a.Id, a.CrisisEventId, a.Name, a.CenterLatitude, a.CenterLongitude,
            a.RadiusKm, a.BoundaryGeoJson, a.Type)).ToList();
    }

    public async Task<IReadOnlyList<AreaCoverageDto>> GetCoverageAsync(Guid? crisisEventId, CancellationToken ct = default)
    {
        var areas = await _contextRepo.ListOperationalAreasAsync(crisisEventId, ct);
        var requests = await _contextRepo.ListRequestsAsync(crisisEventId, ct);
        var shelters = await _shelters.ListAsync(ct);

        var result = new List<AreaCoverageDto>(areas.Count);
        foreach (var area in areas)
        {
            var areaRequests = requests.Where(r => r.OperationalAreaId == area.Id).ToList();
            var openRequests = areaRequests.Where(r =>
                r.Status is not (RequestStatus.Closed or RequestStatus.Rejected or RequestStatus.Delivered or RequestStatus.Merged)).ToList();
            var criticalRequests = openRequests.Count(r => r.Priority == Priority.Critical);
            var peopleAffectedOpen = openRequests.Sum(r => Math.Max(1, r.HouseholdSize ?? r.PeopleAffected));

            var areaShelters = shelters
                .Where(s => s.OperationalAreaId == area.Id && s.Status != ShelterStatus.Closed)
                .ToList();

            var openShelters = areaShelters.Count(s => s.Status == ShelterStatus.Open);
            var totalCap = areaShelters.Sum(s => s.Capacity);
            var currentOcc = areaShelters.Sum(s => s.CurrentOccupancy);
            var availCap = Math.Max(0, totalCap - currentOcc);

            var coverageRatio = peopleAffectedOpen == 0
                ? (availCap > 0 ? 1m : 0m)
                : Math.Round(Math.Min(1m, (decimal)availCap / peopleAffectedOpen), 2);
            var gap = Math.Max(0, peopleAffectedOpen - availCap);

            result.Add(new AreaCoverageDto(
                area.Id,
                area.Name,
                area.CrisisEventId,
                area.CenterLatitude,
                area.CenterLongitude,
                area.RadiusKm,
                areaRequests.Count,
                openRequests.Count,
                criticalRequests,
                peopleAffectedOpen,
                areaShelters.Count,
                openShelters,
                totalCap,
                currentOcc,
                availCap,
                coverageRatio,
                gap));
        }

        return result;
    }
}
