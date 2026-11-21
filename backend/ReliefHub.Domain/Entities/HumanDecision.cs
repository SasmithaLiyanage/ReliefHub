using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Human decision recorded for an AI recommendation.</summary>
public class HumanDecision
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AiRecommendationId { get; set; }
    public DecisionType Decision { get; set; }
    public Guid DecidedByUserId { get; set; }
    public string DecidedByRole { get; set; } = "";
    public string? FinalValue { get; set; }
    public string? Reason { get; set; }
    public DateTime DecidedAtUtc { get; set; } = DateTime.UtcNow;
}
