using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// Strategy &amp; Factory-backed maps service using Google Maps (when configured) or free
/// OpenStreetMap Nominatim + OSRM via Polly-resilient HttpClient, persisted in RouteCache,
/// with automatic Haversine fallback when providers are unavailable.
/// </summary>
public class ResilientMapService : IMapService
{
    private const decimal FallbackAverageSpeedKmH = 35m;

    private static readonly Dictionary<string, GeoLocationDto> SriLankaFallbackLocations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["colombo"] = new(6.9271m, 79.8612m, "Colombo, Western Province, Sri Lanka", "Colombo", "Western"),
        ["kelaniya"] = new(6.9687m, 79.9221m, "Kelaniya, Gampaha, Sri Lanka", "Gampaha", "Western"),
        ["kolonnawa"] = new(6.9320m, 79.8947m, "Kolonnawa, Colombo, Sri Lanka", "Colombo", "Western"),
        ["kaduwela"] = new(6.9310m, 79.9835m, "Kaduwela, Colombo, Sri Lanka", "Colombo", "Western"),
        ["gampaha"] = new(7.0840m, 80.0098m, "Gampaha, Western Province, Sri Lanka", "Gampaha", "Western"),
        ["kalutara"] = new(6.5854m, 79.9607m, "Kalutara, Western Province, Sri Lanka", "Kalutara", "Western"),
        ["ratnapura"] = new(6.6828m, 80.3992m, "Ratnapura, Sabaragamuwa, Sri Lanka", "Ratnapura", "Sabaragamuwa"),
        ["kegalle"] = new(7.2513m, 80.3464m, "Kegalle, Sabaragamuwa, Sri Lanka", "Kegalle", "Sabaragamuwa"),
        ["badulla"] = new(6.9934m, 81.0550m, "Badulla, Uva Province, Sri Lanka", "Badulla", "Uva"),
        ["batticaloa"] = new(7.7310m, 81.6747m, "Batticaloa, Eastern Province, Sri Lanka", "Batticaloa", "Eastern"),
        ["kandy"] = new(7.2906m, 80.6337m, "Kandy, Central Province, Sri Lanka", "Kandy", "Central"),
        ["galle"] = new(6.0535m, 80.2210m, "Galle, Southern Province, Sri Lanka", "Galle", "Southern")
    };

    private readonly HttpClient _http;
    private readonly IRouteCacheRepository _routeCache;
    private readonly IUnitOfWork _uow;
    private readonly MapsOptions _options;
    private readonly ILogger<ResilientMapService> _logger;

    public ResilientMapService(
        HttpClient http,
        IRouteCacheRepository routeCache,
        IUnitOfWork uow,
        IOptions<MapsOptions> options,
        ILogger<ResilientMapService> logger)
    {
        _http = http;
        _routeCache = routeCache;
        _uow = uow;
        _options = options.Value;
        _logger = logger;
    }

    private bool UseGoogle => !string.IsNullOrWhiteSpace(_options.GoogleApiKey);

    public async Task<GeoLocationDto?> GeocodeAsync(string query, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        var trimmed = query.Trim();

        try
        {
            if (UseGoogle)
            {
                var url = $"https://maps.googleapis.com/maps/api/geocode/json?address={Uri.EscapeDataString(trimmed)}&region=lk&key={Uri.EscapeDataString(_options.GoogleApiKey!)}";
                var json = await GetJsonAsync(url, ct);
                if (json.HasValue && json.Value.TryGetProperty("results", out var results) && results.GetArrayLength() > 0)
                {
                    var first = results[0];
                    var loc = first.GetProperty("geometry").GetProperty("location");
                    var formatted = first.TryGetProperty("formatted_address", out var fa) ? fa.GetString() : trimmed;
                    return new GeoLocationDto(loc.GetProperty("lat").GetDecimal(), loc.GetProperty("lng").GetDecimal(), formatted);
                }
            }
            else
            {
                var baseUrl = _options.NominatimBaseUrl.TrimEnd('/');
                var url = $"{baseUrl}/search?q={Uri.EscapeDataString(trimmed)}&format=json&limit=1&addressdetails=1&countrycodes=lk";
                var json = await GetJsonAsync(url, ct);
                if (json.HasValue && json.Value.ValueKind == JsonValueKind.Array && json.Value.GetArrayLength() > 0)
                {
                    var first = json.Value[0];
                    if (decimal.TryParse(first.GetProperty("lat").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) &&
                        decimal.TryParse(first.GetProperty("lon").GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lng))
                    {
                        var display = first.TryGetProperty("display_name", out var dn) ? dn.GetString() : trimmed;
                        string? district = null;
                        string? province = null;
                        if (first.TryGetProperty("address", out var addr))
                        {
                            district = TryGetString(addr, "state_district") ?? TryGetString(addr, "county") ?? TryGetString(addr, "city");
                            province = TryGetString(addr, "state");
                        }
                        return new GeoLocationDto(lat, lng, display, district, province);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Maps Geocode failed for query '{Query}', falling back to local Sri Lanka index.", trimmed);
        }

        // Local Sri Lanka fallback so callers never fail when external maps API is down
        foreach (var kvp in SriLankaFallbackLocations)
        {
            if (trimmed.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                return kvp.Value;
        }

        return null;
    }

    public async Task<GeoLocationDto?> ReverseGeocodeAsync(decimal lat, decimal lng, CancellationToken ct = default)
    {
        try
        {
            var latStr = lat.ToString(CultureInfo.InvariantCulture);
            var lngStr = lng.ToString(CultureInfo.InvariantCulture);

            if (UseGoogle)
            {
                var url = $"https://maps.googleapis.com/maps/api/geocode/json?latlng={latStr},{lngStr}&key={Uri.EscapeDataString(_options.GoogleApiKey!)}";
                var json = await GetJsonAsync(url, ct);
                if (json.HasValue && json.Value.TryGetProperty("results", out var results) && results.GetArrayLength() > 0)
                {
                    var formatted = results[0].TryGetProperty("formatted_address", out var fa) ? fa.GetString() : null;
                    return new GeoLocationDto(lat, lng, formatted);
                }
            }
            else
            {
                var baseUrl = _options.NominatimBaseUrl.TrimEnd('/');
                var url = $"{baseUrl}/reverse?lat={latStr}&lon={lngStr}&format=json&addressdetails=1";
                var json = await GetJsonAsync(url, ct);
                if (json.HasValue)
                {
                    var display = json.Value.TryGetProperty("display_name", out var dn) ? dn.GetString() : null;
                    string? district = null;
                    string? province = null;
                    if (json.Value.TryGetProperty("address", out var addr))
                    {
                        district = TryGetString(addr, "state_district") ?? TryGetString(addr, "county") ?? TryGetString(addr, "city");
                        province = TryGetString(addr, "state");
                    }
                    return new GeoLocationDto(lat, lng, display ?? $"{lat:F4}, {lng:F4}", district, province);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Maps ReverseGeocode failed for ({Lat}, {Lng}), returning coordinate fallback.", lat, lng);
        }

        return new GeoLocationDto(lat, lng, $"{lat:F4}, {lng:F4}");
    }

    public async Task<RouteResultDto> GetRouteAsync(
        decimal fromLat,
        decimal fromLng,
        decimal toLat,
        decimal toLng,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        try
        {
            var cached = await _routeCache.GetValidAsync(fromLat, fromLng, toLat, toLng, now, ct);
            if (cached is not null)
            {
                return new RouteResultDto(
                    cached.DistanceKm,
                    cached.DurationMinutes,
                    cached.Provider,
                    IsFallback: cached.Provider == "haversine_fallback",
                    FromCache: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "RouteCache lookup failed; continuing to provider.");
        }

        RouteResultDto? providerResult = null;
        try
        {
            providerResult = UseGoogle
                ? await QueryGoogleRouteAsync(fromLat, fromLng, toLat, toLng, ct)
                : await QueryOsrmRouteAsync(fromLat, fromLng, toLat, toLng, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "External routing provider failed; falling back to Haversine distance.");
        }

        if (providerResult is not null)
        {
            await TryCacheRouteAsync(fromLat, fromLng, toLat, toLng, providerResult, now, ct);
            return providerResult;
        }

        // Haversine fallback when provider is down or returns unusable data
        var haversineKm = GeoDistance.CalculateKm(fromLat, fromLng, toLat, toLng);
        var durationMins = Math.Max(1, (int)Math.Round((haversineKm / FallbackAverageSpeedKmH) * 60m));
        return new RouteResultDto(haversineKm, durationMins, "haversine_fallback", IsFallback: true, FromCache: false);
    }

    private async Task<RouteResultDto?> QueryOsrmRouteAsync(
        decimal fromLat,
        decimal fromLng,
        decimal toLat,
        decimal toLng,
        CancellationToken ct)
    {
        var baseUrl = _options.OsrmBaseUrl.TrimEnd('/');
        var url = string.Format(
            CultureInfo.InvariantCulture,
            "{0}/route/v1/driving/{1},{2};{3},{4}?overview=false",
            baseUrl, fromLng, fromLat, toLng, toLat);

        var json = await GetJsonAsync(url, ct);
        if (!json.HasValue || !json.Value.TryGetProperty("routes", out var routes) || routes.GetArrayLength() == 0)
            return null;

        var first = routes[0];
        var distanceMeters = first.GetProperty("distance").GetDecimal();
        var durationSeconds = first.GetProperty("duration").GetDecimal();

        return new RouteResultDto(
            DistanceKm: Math.Round(distanceMeters / 1000m, 2),
            DurationMinutes: Math.Max(1, (int)Math.Round(durationSeconds / 60m)),
            Provider: "osrm",
            IsFallback: false,
            FromCache: false);
    }

    private async Task<RouteResultDto?> QueryGoogleRouteAsync(
        decimal fromLat,
        decimal fromLng,
        decimal toLat,
        decimal toLng,
        CancellationToken ct)
    {
        var url = string.Format(
            CultureInfo.InvariantCulture,
            "https://maps.googleapis.com/maps/api/directions/json?origin={0},{1}&destination={2},{3}&key={4}",
            fromLat, fromLng, toLat, toLng, Uri.EscapeDataString(_options.GoogleApiKey!));

        var json = await GetJsonAsync(url, ct);
        if (!json.HasValue || !json.Value.TryGetProperty("routes", out var routes) || routes.GetArrayLength() == 0)
            return null;

        var leg = routes[0].GetProperty("legs")[0];
        var distanceMeters = leg.GetProperty("distance").GetProperty("value").GetDecimal();
        var durationSeconds = leg.GetProperty("duration").GetProperty("value").GetDecimal();

        return new RouteResultDto(
            DistanceKm: Math.Round(distanceMeters / 1000m, 2),
            DurationMinutes: Math.Max(1, (int)Math.Round(durationSeconds / 60m)),
            Provider: "google_maps",
            IsFallback: false,
            FromCache: false);
    }

    private async Task<JsonElement?> GetJsonAsync(string url, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!req.Headers.UserAgent.Any())
            req.Headers.UserAgent.ParseAdd(_options.UserAgent);

        using var resp = await _http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogWarning("Maps API returned HTTP {StatusCode} for {Url}", (int)resp.StatusCode, url);
            return null;
        }

        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return doc.RootElement.Clone();
    }

    private async Task TryCacheRouteAsync(
        decimal fromLat,
        decimal fromLng,
        decimal toLat,
        decimal toLng,
        RouteResultDto result,
        DateTime nowUtc,
        CancellationToken ct)
    {
        try
        {
            await _routeCache.AddAsync(new RouteCache
            {
                OriginLatitude = fromLat,
                OriginLongitude = fromLng,
                DestinationLatitude = toLat,
                DestinationLongitude = toLng,
                DistanceKm = result.DistanceKm,
                DurationMinutes = result.DurationMinutes,
                Provider = result.Provider,
                CachedAtUtc = nowUtc,
                ExpiresAtUtc = nowUtc.AddHours(Math.Max(1, _options.CacheHours))
            }, ct);
            await _uow.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist RouteCache entry; ignoring so workflow continues.");
        }
    }

    private static string? TryGetString(JsonElement element, string property)
        => element.TryGetProperty(property, out var val) && val.ValueKind == JsonValueKind.String
            ? val.GetString()
            : null;
}
