using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Historical status change for an assistance request.</summary>
public class RequestHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public RequestStatus? FromStatus { get; set; }
    public RequestStatus ToStatus { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public string? Note { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
