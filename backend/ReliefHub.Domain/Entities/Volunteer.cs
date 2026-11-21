using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Volunteer profile associated with an application user.</summary>
public class Volunteer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string? Phone { get; set; }
    public decimal? HomeLatitude { get; set; }
    public decimal? HomeLongitude { get; set; }
    public decimal MaxTravelKm { get; set; }
    public string Languages { get; set; } = "";
    public bool IsVerified { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public VolunteerStatus Status { get; set; } = VolunteerStatus.Pending;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
