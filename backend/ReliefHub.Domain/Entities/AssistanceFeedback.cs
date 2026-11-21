namespace ReliefHub.Domain.Entities;

/// <summary>Citizen feedback submitted for an assistance request.</summary>
public class AssistanceFeedback
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
