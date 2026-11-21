namespace ReliefHub.Domain.Entities;

/// <summary>Person or organisation providing a donation.</summary>
public class Donor
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public Guid? OrganisationId { get; set; }
    public string DisplayName { get; set; } = "";
    public string? Email { get; set; }
    public bool IsAnonymous { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
