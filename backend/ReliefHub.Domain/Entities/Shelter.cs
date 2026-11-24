using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Emergency shelter available for crisis response.</summary>
public class Shelter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public Guid OrganisationId { get; set; }
    public Guid? CrisisEventId { get; set; }
    public Guid? OperationalAreaId { get; set; }
    public string AddressText { get; set; } = "";
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public int Capacity { get; set; }
    public int CurrentOccupancy { get; set; }
    public bool IsAccessible { get; set; }
    public ShelterStatus Status { get; set; } = ShelterStatus.Planned;
    public string? ContactPhone { get; set; }
    public string? ContactPerson { get; set; }
    public string? District { get; set; }
    public string? Province { get; set; }
    public Guid? ManagerUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
