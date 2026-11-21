using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

public class PartnerRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestingOrganisationId { get; set; }
    public Guid PartnerOrganisationId { get; set; }
    public PartnerRequestType Type { get; set; }
    public string Description { get; set; } = "";
    public Guid? ResourceTypeId { get; set; }
    public decimal? Quantity { get; set; }
    public PartnerRequestStatus Status { get; set; } = PartnerRequestStatus.Pending;
    public Guid CrisisEventId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAtUtc { get; set; }
}
