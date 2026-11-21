using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Resource request exchanged between partner organisations.</summary>
public class PartnerResourceRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestingOrganisationId { get; set; }
    public Guid PartnerOrganisationId { get; set; }
    public Guid ResourceTypeId { get; set; }
    public decimal Quantity { get; set; }
    public PartnerRequestStatus Status { get; set; } = PartnerRequestStatus.Pending;
    public Guid CrisisEventId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAtUtc { get; set; }
}
