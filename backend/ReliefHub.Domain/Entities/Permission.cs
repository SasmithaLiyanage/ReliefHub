namespace ReliefHub.Domain.Entities;

/// <summary>Permission that can be assigned to an application role.</summary>
public class Permission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
}
