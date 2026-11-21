using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

public class CommunicationTemplate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public CommunicationType Type { get; set; }
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public string Language { get; set; } = "en";
    public string VariablesJson { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
}
