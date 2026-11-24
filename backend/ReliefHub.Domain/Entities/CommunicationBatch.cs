using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

public class CommunicationBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public CommunicationType Type { get; set; }
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public int RecipientCount { get; set; }
    public int DeliveredCount { get; set; }
    public int FailedCount { get; set; }
    public bool IsDuplicateSuppressed { get; set; }
    public Guid? TemplateId { get; set; }
    public string Language { get; set; } = "en";
    public CommunicationStatus Status { get; set; } = CommunicationStatus.Draft;
    public Guid? CrisisEventId { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
