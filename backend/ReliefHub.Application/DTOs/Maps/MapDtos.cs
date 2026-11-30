using System.ComponentModel.DataAnnotations;

namespace ReliefHub.Application.DTOs.Maps;

/// <summary>Geographic location payload aligned with frontend GeoLocation.</summary>
public record GeoLocationDto(
    [Range(-90, 90)] decimal Lat,
    [Range(-180, 180)] decimal Lng,
    [MaxLength(500)] string? Address = null,
    [MaxLength(100)] string? District = null,
    [MaxLength(100)] string? Province = null);

/// <summary>Route calculation result including fallback metadata.</summary>
public record RouteResultDto(
    decimal DistanceKm,
    int DurationMinutes,
    string Provider,
    bool IsFallback,
    bool FromCache = false);

/// <summary>Service area polygon or radius circle for crisis mapping.</summary>
public record ServiceAreaDto(
    Guid Id,
    Guid CrisisEventId,
    string Name,
    decimal CenterLatitude,
    decimal CenterLongitude,
    decimal RadiusKm,
    string? BoundaryGeoJson,
    string Type);

/// <summary>Operational area coverage comparing active demand against shelter capacity.</summary>
public record AreaCoverageDto(
    Guid OperationalAreaId,
    string Name,
    Guid CrisisEventId,
    decimal CenterLatitude,
    decimal CenterLongitude,
    decimal RadiusKm,
    int TotalRequests,
    int OpenRequests,
    int CriticalRequests,
    int PeopleAffectedOpenRequests,
    int ShelterCount,
    int OpenShelterCount,
    int TotalShelterCapacity,
    int CurrentShelterOccupancy,
    int AvailableShelterCapacity,
    decimal CapacityCoverageRatio,
    int CapacityGap);
