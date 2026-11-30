using ReliefHub.Domain.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReliefHub.Domain.Entities;

/// <summary>Volunteer profile associated with an application user.</summary>
public class Volunteer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid? CrisisEventId { get; set; }
    public string? Phone { get; set; }
    public decimal? HomeLatitude { get; set; }
    public decimal? HomeLongitude { get; set; }
    public string? AddressText { get; set; }
    public string? District { get; set; }
    public string? Province { get; set; }
    public decimal MaxTravelKm { get; set; }
    public string Languages { get; set; } = "";
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Pending;
    public Guid? VerifiedByUserId { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public VolunteerStatus Status { get; set; } = VolunteerStatus.Unavailable;
    [NotMapped]
    public decimal Rating { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
