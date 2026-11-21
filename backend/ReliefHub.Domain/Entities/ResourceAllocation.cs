using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Allocation of inventory resources to an assistance request.</summary>
public class ResourceAllocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid InventoryItemId { get; set; }
    public decimal Quantity { get; set; }
    public ResourceAllocationStatus Status { get; set; } = ResourceAllocationStatus.Proposed;
    public Guid? AlternativeOfAllocationId { get; set; }
    public Guid? AiRecommendationId { get; set; }
    public decimal? PriorityScoreAtAllocation { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ApprovedAtUtc { get; set; }
}
