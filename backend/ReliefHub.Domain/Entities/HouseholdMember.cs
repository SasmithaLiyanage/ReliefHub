namespace ReliefHub.Domain.Entities;

public class HouseholdMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HouseholdProfileId { get; set; }
    public string Name { get; set; } = "";
    public int? Age { get; set; }
    public string? Gender { get; set; }
    public string Relationship { get; set; } = "";
    public string? SpecialNeeds { get; set; }
}
