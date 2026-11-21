namespace ReliefHub.Domain.Entities;

/// <summary>Warehouse or depot holding relief resources.</summary>
public class Warehouse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public Guid OrganisationId { get; set; }
    public Guid? CrisisEventId { get; set; }
    public string AddressText { get; set; } = "";
    public string? District { get; set; }
    public string? Province { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public bool IsActive { get; set; } = true;
}
