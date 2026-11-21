namespace ReliefHub.Domain.Entities;

/// <summary>Skill and proficiency level held by a volunteer.</summary>
public class VolunteerSkill
{
    public Guid VolunteerId { get; set; }
    public Guid SkillId { get; set; }
    public int Level { get; set; }
}
