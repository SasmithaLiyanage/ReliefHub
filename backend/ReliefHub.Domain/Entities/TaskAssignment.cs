using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Volunteer assignment and outcome for a volunteer task.</summary>
public class TaskAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VolunteerTaskId { get; set; }
    public Guid VolunteerId { get; set; }
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Offered;
    public Guid? AiRecommendationId { get; set; }
    public decimal? MatchScore { get; set; }
    public DateTime OfferedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public decimal? HoursWorked { get; set; }
}
