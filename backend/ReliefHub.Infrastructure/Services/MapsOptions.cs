namespace ReliefHub.Infrastructure.Services;

/// <summary>Configuration options for geocoding and routing providers.</summary>
public class MapsOptions
{
    public string? GoogleApiKey { get; set; }
    public string NominatimBaseUrl { get; set; } = "https://nominatim.openstreetmap.org";
    public string OsrmBaseUrl { get; set; } = "https://router.project-osrm.org";
    public int CacheHours { get; set; } = 24;
    public int RequestTimeoutSeconds { get; set; } = 5;
    public string UserAgent { get; set; } = "ReliefHub-SriLanka/1.0";
}
