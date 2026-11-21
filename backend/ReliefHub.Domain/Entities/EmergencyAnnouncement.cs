using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Approved public announcement for a crisis event.</summary>
public class EmergencyAnnouncement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CrisisEventId { get; set; }
    public Guid? OperationalAreaId { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string Languages { get; set; } = "en";
    public Severity Severity { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
}
