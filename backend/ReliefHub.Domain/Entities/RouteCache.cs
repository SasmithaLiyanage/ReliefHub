namespace ReliefHub.Domain.Entities;

/// <summary>Cached route calculation between two geographic coordinates.</summary>
public class RouteCache
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public decimal OriginLatitude { get; set; }
    public decimal OriginLongitude { get; set; }
    public decimal DestinationLatitude { get; set; }
    public decimal DestinationLongitude { get; set; }
    public decimal DistanceKm { get; set; }
    public int DurationMinutes { get; set; }
    public string Provider { get; set; } = "";
    public DateTime CachedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
}
