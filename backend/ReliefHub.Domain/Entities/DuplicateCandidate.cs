using ReliefHub.Domain.Enums;

namespace ReliefHub.Domain.Entities;

/// <summary>Potential duplicate relationship between two assistance requests.</summary>
public class DuplicateCandidate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid CandidateRequestId { get; set; }
    public decimal SimilarityScore { get; set; }
    public DuplicateStatus Status { get; set; } = DuplicateStatus.Pending;
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}
