namespace ReliefHub.Domain.Entities;

/// <summary>Geographic operating area associated with a crisis.</summary>
public class OperationalArea
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CrisisEventId { get; set; }
    public string Name { get; set; } = "";
    public string Country { get; set; } = "";
    public decimal CenterLatitude { get; set; }
    public decimal CenterLongitude { get; set; }
    public decimal RadiusKm { get; set; }
    public string? BoundaryGeoJson { get; set; }
    public Guid? ManagedByOrganisationId { get; set; }
}
