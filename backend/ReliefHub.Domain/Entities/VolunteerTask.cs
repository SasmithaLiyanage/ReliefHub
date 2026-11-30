using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Volunteer task created for crisis response operations.</summary>
public class VolunteerTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CrisisEventId { get; set; }
    public Guid? OperationalAreaId { get; set; }
    public Guid? RequestId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid? RequiredSkillId { get; set; }
    public int VolunteersNeeded { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? AddressText { get; set; }
    public string? District { get; set; }
    public string? Province { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public VolunteerTaskStatus Status { get; set; } = VolunteerTaskStatus.Assigned;
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
