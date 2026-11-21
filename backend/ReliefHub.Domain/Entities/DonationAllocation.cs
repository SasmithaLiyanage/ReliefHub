namespace ReliefHub.Domain.Entities;

/// <summary>Approved use of a donation for a crisis or resource allocation.</summary>
public class DonationAllocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DonationId { get; set; }
    public Guid CrisisEventId { get; set; }
    public Guid? ResourceAllocationId { get; set; }
    public decimal Amount { get; set; }
    public string Purpose { get; set; } = "";
    public Guid ApprovedByUserId { get; set; }
    public DateTime AllocatedAtUtc { get; set; } = DateTime.UtcNow;
}
