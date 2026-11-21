using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>AI or rule-based recommendation awaiting human oversight.</summary>
public class AiRecommendation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public AiRecommendationType Type { get; set; }
    public string TargetEntityType { get; set; } = "";
    public Guid TargetEntityId { get; set; }
    public Guid? RequestId { get; set; }
    public string ModelName { get; set; } = "";
    public string ModelVersion { get; set; } = "";
    public string InputSummary { get; set; } = "";
    public string OutputJson { get; set; } = "";
    public string SuggestedValue { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public string Rationale { get; set; } = "";
    public bool IsFallbackRule { get; set; }
    public RecommendationStatus Status { get; set; } = RecommendationStatus.Pending;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
