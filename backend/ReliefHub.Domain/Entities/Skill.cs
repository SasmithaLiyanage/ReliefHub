namespace ReliefHub.Domain.Entities;

/// <summary>Skill that can be required by a volunteer task.</summary>
public class Skill
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
}
