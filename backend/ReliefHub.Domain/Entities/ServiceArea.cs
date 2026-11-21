namespace ReliefHub.Domain.Entities;

/// <summary>Geographic service area for crisis assistance operations.</summary>
public class ServiceArea
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CrisisEventId { get; set; }
    public string Name { get; set; } = "";
    public decimal CenterLatitude { get; set; }
    public decimal CenterLongitude { get; set; }
    public decimal RadiusKm { get; set; }
    public string? BoundaryGeoJson { get; set; }
    public string Type { get; set; } = "ServiceCentre";
}
