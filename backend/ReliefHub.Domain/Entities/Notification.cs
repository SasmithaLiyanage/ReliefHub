using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Notification generated for a user from a domain event.</summary>
public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecipientUserId { get; set; }
    public NotificationType Severity { get; set; } = NotificationType.Info;
    public string? ActionUrl { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public NotificationChannel Channel { get; set; }
    public string TemplateKey { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public string Language { get; set; } = "en";
    public Guid EventId { get; set; }
    public NotificationStatus Status { get; set; } = NotificationStatus.Pending;
    public int AttemptCount { get; set; }
    public string? LastError { get; set; }
    public DateTime ScheduledAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? ExternalMessageId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
