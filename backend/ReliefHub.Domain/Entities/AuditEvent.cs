namespace ReliefHub.Domain.Entities;

/// <summary>Append-only record of security and business events (also used later for AI decisions).</summary>
public class AuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public Guid? ActorUserId { get; set; }
    public string? ActorName { get; set; }
    public string? ActorRole { get; set; }
    public bool IsAiRelated { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public string? OriginalValue { get; set; }
    public string? NewValue { get; set; }
    public string? IpAddress { get; set; }
}
