using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

/// <summary>
/// Repository pattern: Abstracts data access for AssistanceRequest entities.
/// </summary>
public interface IAssistanceRequestRepository
{
    Task<AssistanceRequest?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<AssistanceRequest?> GetByReferenceNumberAsync(string referenceNumber, CancellationToken ct = default);
    Task<AssistanceRequest?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);
    Task<List<AssistanceRequest>> GetByRequesterUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<(List<AssistanceRequest> Items, int TotalCount)> ListAsync(
        Guid? crisisEventId,
        RequestStatus? status,
        RequestCategory? category,
        Priority? priority,
        Guid? operationalAreaId,
        string? search,
        bool? overdue,
        bool? suspicious,
        int page,
        int pageSize,
        string? sortBy,
        bool sortDescending,
        CancellationToken ct = default);
    Task AddAsync(AssistanceRequest request, CancellationToken ct = default);
    Task UpdateAsync(AssistanceRequest request, CancellationToken ct = default);
    Task<string> GenerateReferenceNumberAsync(CancellationToken ct = default);
    Task<List<AssistanceRequest>> GetPotentialDuplicatesAsync(
        Guid excludeRequestId,
        RequestCategory category,
        DateTime sinceUtc,
        CancellationToken ct = default);
    Task<Guid> GetDefaultCrisisEventIdAsync(string? district, CancellationToken ct = default);
    Task<HouseholdProfile?> GetHouseholdByIdAsync(Guid householdId, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for RequestEvidence entities.
/// </summary>
public interface IRequestEvidenceRepository
{
    Task<RequestEvidence?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<RequestEvidence>> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default);
    Task AddAsync(RequestEvidence evidence, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for RequestHistory entities.
/// </summary>
public interface IRequestHistoryRepository
{
    Task<List<RequestHistory>> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default);
    Task AddAsync(RequestHistory history, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for DuplicateCandidate entities.
/// </summary>
public interface IDuplicateCandidateRepository
{
    Task<DuplicateCandidate?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<DuplicateCandidate?> GetPairAsync(Guid requestId, Guid candidateRequestId, CancellationToken ct = default);
    Task<List<DuplicateCandidate>> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default);
    Task AddAsync(DuplicateCandidate candidate, CancellationToken ct = default);
    Task UpdateAsync(DuplicateCandidate candidate, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for AiRecommendation entities.
/// </summary>
public interface IAiRecommendationRepository
{
    Task<AiRecommendation?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<AiRecommendation?> GetLatestByRequestIdAsync(Guid requestId, CancellationToken ct = default);
    Task<List<AiRecommendation>> ListAsync(
        Guid? requestId,
        RecommendationStatus? status,
        AiRecommendationType? type,
        CancellationToken ct = default);
    Task AddAsync(AiRecommendation recommendation, CancellationToken ct = default);
    Task UpdateAsync(AiRecommendation recommendation, CancellationToken ct = default);
    Task<(int Total, int Approved, int Modified, int Rejected, int Deferred, decimal AvgConfidence, int FallbackCount)> GetStatsAsync(CancellationToken ct = default);
    Task<string?> GetRequestOutboxAiStateAsync(Guid requestId, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for HumanDecision entities.
/// </summary>
public interface IHumanDecisionRepository
{
    Task<HumanDecision?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<HumanDecision?> GetByRecommendationIdAsync(Guid recommendationId, CancellationToken ct = default);
    Task AddAsync(HumanDecision decision, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for AssistanceFeedback entities.
/// </summary>
public interface IAssistanceFeedbackRepository
{
    Task<AssistanceFeedback?> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default);
    Task AddAsync(AssistanceFeedback feedback, CancellationToken ct = default);
}

/// <summary>
/// Repository pattern: Abstracts data access for AuditEvent entities.
/// </summary>
public interface IAuditEventRepository
{
    Task<(List<AuditEvent> Items, int TotalCount)> ListAiAuditsAsync(
        Guid? userId,
        string? action,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize,
        CancellationToken ct = default);
    Task AddAsync(AuditEvent auditEvent, CancellationToken ct = default);
}
