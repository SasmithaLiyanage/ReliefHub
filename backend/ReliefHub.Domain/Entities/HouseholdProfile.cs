namespace ReliefHub.Domain.Entities;

/// <summary>Household information used to support a citizen assistance request.</summary>
public class HouseholdProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string HouseholdName { get; set; } = "";
    public int MemberCount { get; set; }
    public string? Phone { get; set; }
    public string? AddressText { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string PreferredLanguage { get; set; } = "en";
    public bool HasElderly { get; set; }
    public bool HasChildren { get; set; }
    public bool HasDisabledMember { get; set; }
    public string? MedicalNeeds { get; set; }
    public string? SpecialNeedsJson { get; set; }
    public ICollection<HouseholdMember> Members { get; set; } = new List<HouseholdMember>();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
