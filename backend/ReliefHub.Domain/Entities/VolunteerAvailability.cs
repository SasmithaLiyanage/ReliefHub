namespace ReliefHub.Domain.Entities;

/// <summary>Weekly recurring time window during which a volunteer is available.</summary>
public class VolunteerAvailability
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VolunteerId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}
