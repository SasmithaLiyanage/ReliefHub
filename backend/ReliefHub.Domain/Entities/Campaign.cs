using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Fundraising campaign associated with a crisis event.</summary>
public class Campaign
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid CrisisEventId { get; set; }
    public decimal TargetAmount { get; set; }
    public string Currency { get; set; } = "LKR";
    public DateTime StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public CampaignStatus Status { get; set; } = CampaignStatus.Draft;
    public Guid CreatedByUserId { get; set; }
}
