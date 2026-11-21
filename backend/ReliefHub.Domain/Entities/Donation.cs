using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Monetary or material donation submitted to a campaign.</summary>
public class Donation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DonorId { get; set; }
    public Guid CampaignId { get; set; }
    public string DonorName { get; set; } = "";
    public DonationType Type { get; set; }
    public decimal? Amount { get; set; }
    public string Currency { get; set; } = "LKR";
    public Guid? ResourceTypeId { get; set; }
    public decimal? Quantity { get; set; }
    public string? MaterialDescription { get; set; }
    public string? PaymentReference { get; set; }
    public DonationStatus Status { get; set; } = DonationStatus.Received;
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<DonationItem> Items { get; set; } = new List<DonationItem>();
}
