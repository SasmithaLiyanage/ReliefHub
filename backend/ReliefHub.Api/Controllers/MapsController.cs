using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Api.Controllers;

/// <summary>Maps geocoding, resilient routing with Haversine fallback, service areas, and operational area coverage.</summary>
[ApiController]
[Route("api/maps")]
[Authorize(Policy = Policies.AuthenticatedUser)]
public class MapsController : ControllerBase
{
    private readonly IMapService _mapService;
    private readonly IMapCoverageService _coverageService;

    public MapsController(IMapService mapService, IMapCoverageService coverageService)
    {
        _mapService = mapService;
        _coverageService = coverageService;
    }

    /// <summary>Geocodes a Sri Lankan address or place query into geographic coordinates.</summary>
    [HttpGet("geocode")]
    [ProducesResponseType(typeof(GeoLocationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GeoLocationDto>> Geocode([FromQuery] string q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q))
            throw new AppException(400, "Query parameter 'q' is required.");

        var loc = await _mapService.GeocodeAsync(q, ct)
            ?? throw new AppException(404, $"No location found for '{q}'.");
        return Ok(loc);
    }

    /// <summary>Reverse-geocodes coordinates into a human-readable address.</summary>
    [HttpGet("reverse-geocode")]
    [ProducesResponseType(typeof(GeoLocationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<GeoLocationDto>> ReverseGeocode(
        [FromQuery] decimal lat,
        [FromQuery] decimal lng,
        CancellationToken ct)
    {
        if (lat < -90 || lat > 90 || lng < -180 || lng > 180)
            throw new AppException(400, "Invalid latitude or longitude range.");

        var loc = await _mapService.ReverseGeocodeAsync(lat, lng, ct);
        return Ok(loc);
    }

    /// <summary>Calculates route distance and duration between 'from=lat,lng' and 'to=lat,lng' with RouteCache and Haversine fallback.</summary>
    [HttpGet("route")]
    [ProducesResponseType(typeof(RouteResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<RouteResultDto>> Route(
        [FromQuery] string from,
        [FromQuery] string to,
        CancellationToken ct)
    {
        var (fromLat, fromLng) = ParseLatLng(from, "from");
        var (toLat, toLng) = ParseLatLng(to, "to");
        return Ok(await _mapService.GetRouteAsync(fromLat, fromLng, toLat, toLng, ct));
    }

    /// <summary>Lists defined geographic service areas for crisis operations.</summary>
    [HttpGet("service-areas")]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceAreaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<ServiceAreaDto>>> ServiceAreas(
        [FromQuery] Guid? crisisEventId,
        CancellationToken ct)
        => Ok(await _coverageService.GetServiceAreasAsync(crisisEventId, ct));

    /// <summary>Computes requests vs shelter capacity coverage per operational area.</summary>
    [HttpGet("coverage")]
    [ProducesResponseType(typeof(IReadOnlyList<AreaCoverageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<AreaCoverageDto>>> Coverage(
        [FromQuery] Guid? crisisEventId,
        CancellationToken ct)
        => Ok(await _coverageService.GetCoverageAsync(crisisEventId, ct));

    private static (decimal Lat, decimal Lng) ParseLatLng(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new AppException(400, $"Query parameter '{paramName}' is required in 'lat,lng' format.");

        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 ||
            !decimal.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
            !decimal.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lng) ||
            lat < -90 || lat > 90 || lng < -180 || lng > 180)
        {
            throw new AppException(400, $"Invalid '{paramName}' coordinate. Expected 'lat,lng'.");
        }

        return (lat, lng);
    }
}
