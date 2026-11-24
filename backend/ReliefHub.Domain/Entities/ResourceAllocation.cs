using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Allocation of inventory resources to an assistance request.</summary>
public class ResourceAllocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid InventoryItemId { get; set; }
    public decimal Quantity { get; set; }
    public string? RecipientLabel { get; set; }
    public string? Notes { get; set; }
    public AllocationStatus Status { get; set; } = AllocationStatus.Requested;
    public Guid? AlternativeOfAllocationId { get; set; }
    public Guid? AiRecommendationId { get; set; }
    public decimal? PriorityScoreAtAllocation { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public Guid? AllocatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ApprovedAtUtc { get; set; }
}
