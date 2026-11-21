using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Facility or service available at a shelter.</summary>
public class ShelterFacility
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ShelterId { get; set; }
    public FacilityType Type { get; set; }
    public bool IsAvailable { get; set; }
    public string? Notes { get; set; }
}
