using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Type and unit of a resource tracked by ReliefHub.</summary>
public class ResourceType
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public ResourceCategory Category { get; set; }
    public string Unit { get; set; } = "";
    public bool IsPerishable { get; set; }
}
