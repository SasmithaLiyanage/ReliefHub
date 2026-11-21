namespace ReliefHub.Domain.Entities;

/// <summary>Campaign expenditure recorded against donated funds.</summary>
public class Expenditure
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CampaignId { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public DateTime SpentAtUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
}
