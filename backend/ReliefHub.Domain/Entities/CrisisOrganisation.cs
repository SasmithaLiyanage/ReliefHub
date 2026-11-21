namespace ReliefHub.Domain.Entities;

/// <summary>Organisation participation in a crisis event.</summary>
public class CrisisOrganisation
{
    public Guid CrisisEventId { get; set; }
    public Guid OrganisationId { get; set; }
    public string ParticipationRole { get; set; } = "";
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
}
