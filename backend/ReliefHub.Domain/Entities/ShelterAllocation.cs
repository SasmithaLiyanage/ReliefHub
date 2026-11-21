using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Household allocation to an emergency shelter.</summary>
public class ShelterAllocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ShelterId { get; set; }
    public Guid HouseholdProfileId { get; set; }
    public Guid? RequestId { get; set; }
    public int PeopleCount { get; set; }
    public ShelterAllocationStatus Status { get; set; } = ShelterAllocationStatus.Reserved;
    public Guid? AiRecommendationId { get; set; }
    public Guid AllocatedByUserId { get; set; }
    public DateTime AllocatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CheckedInAtUtc { get; set; }
    public DateTime? CheckedOutAtUtc { get; set; }
}
