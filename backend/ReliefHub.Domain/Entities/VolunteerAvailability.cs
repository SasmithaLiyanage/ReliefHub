namespace ReliefHub.Domain.Entities;

/// <summary>Time window during which a volunteer is available.</summary>
public class VolunteerAvailability
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VolunteerId { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
}
