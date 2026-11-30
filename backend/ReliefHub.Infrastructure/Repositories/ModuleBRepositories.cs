using Microsoft.EntityFrameworkCore;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Repositories;

/// <summary>
/// Repository pattern: EF Core implementation of IAssistanceRequestRepository.
/// </summary>
public class AssistanceRequestRepository : IAssistanceRequestRepository
{
    private readonly AppDbContext _db;
    public AssistanceRequestRepository(AppDbContext db) => _db = db;

    public async Task<AssistanceRequest?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.AssistanceRequests.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<AssistanceRequest?> GetByReferenceNumberAsync(string referenceNumber, CancellationToken ct = default)
        => await _db.AssistanceRequests.FirstOrDefaultAsync(x => x.ReferenceNumber == referenceNumber, ct);

    public async Task<AssistanceRequest?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default)
        => await _db.AssistanceRequests.FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);

    public async Task<List<AssistanceRequest>> GetByRequesterUserIdAsync(Guid userId, CancellationToken ct = default)
        => await _db.AssistanceRequests
            .Where(x => x.RequesterUserId == userId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(ct);

    public async Task<(List<AssistanceRequest> Items, int TotalCount)> ListAsync(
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
        CancellationToken ct = default)
    {
        var q = _db.AssistanceRequests.AsQueryable();

        if (crisisEventId.HasValue)
            q = q.Where(x => x.CrisisEventId == crisisEventId.Value);

        if (status.HasValue)
            q = q.Where(x => x.Status == status.Value);

        if (category.HasValue)
            q = q.Where(x => x.Category == category.Value);

        if (priority.HasValue)
            q = q.Where(x => x.Priority == priority.Value || x.DeclaredPriority == priority.Value);

        if (operationalAreaId.HasValue)
            q = q.Where(x => x.OperationalAreaId == operationalAreaId.Value);

        if (suspicious.HasValue)
            q = q.Where(x => x.IsFlaggedSuspicious == suspicious.Value);

        if (overdue == true)
        {
            var now = DateTime.UtcNow;
            q = q.Where(x => x.DueByUtc.HasValue && x.DueByUtc.Value < now && x.Status != RequestStatus.Closed && x.Status != RequestStatus.Delivered);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            q = q.Where(x => x.ReferenceNumber.Contains(term) ||
                             x.Description.Contains(term) ||
                             x.AddressText.Contains(term) ||
                             x.Title.Contains(term));
        }

        int totalCount = await q.CountAsync(ct);

        q = (sortBy?.ToLowerInvariant(), sortDescending) switch
        {
            ("priorityscore", true) => q.OrderByDescending(x => x.PriorityScore ?? 0).ThenByDescending(x => x.CreatedAtUtc),
            ("priorityscore", false) => q.OrderBy(x => x.PriorityScore ?? 0).ThenByDescending(x => x.CreatedAtUtc),
            ("referencenumber", true) => q.OrderByDescending(x => x.ReferenceNumber),
            ("referencenumber", false) => q.OrderBy(x => x.ReferenceNumber),
            ("status", true) => q.OrderByDescending(x => x.Status),
            ("status", false) => q.OrderBy(x => x.Status),
            (_, false) => q.OrderBy(x => x.CreatedAtUtc),
            _ => q.OrderByDescending(x => x.CreatedAtUtc)
        };

        int skip = Math.Max(0, (page - 1) * pageSize);
        var items = await q.Skip(skip).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task AddAsync(AssistanceRequest request, CancellationToken ct = default)
        => await _db.AssistanceRequests.AddAsync(request, ct);

    public Task UpdateAsync(AssistanceRequest request, CancellationToken ct = default)
    {
        _db.AssistanceRequests.Update(request);
        return Task.CompletedTask;
    }

    public async Task<string> GenerateReferenceNumberAsync(CancellationToken ct = default)
    {
        int year = DateTime.UtcNow.Year;
        string prefix = $"REQ-{year}-";
        int count = await _db.AssistanceRequests.CountAsync(x => x.ReferenceNumber.StartsWith(prefix), ct);
        return $"{prefix}{(count + 1):D6}";
    }

    public async Task<List<AssistanceRequest>> GetPotentialDuplicatesAsync(
        Guid excludeRequestId,
        RequestCategory category,
        DateTime sinceUtc,
        CancellationToken ct = default)
    {
        return await _db.AssistanceRequests
            .Where(x => x.Id != excludeRequestId &&
                        x.Category == category &&
                        x.CreatedAtUtc >= sinceUtc &&
                        x.Status != RequestStatus.Closed &&
                        x.Status != RequestStatus.Rejected)
            .ToListAsync(ct);
    }

    public async Task<Guid> GetDefaultCrisisEventIdAsync(string? district, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(district))
        {
            var matched = await _db.CrisisEvents
                .Where(c => c.Status == CrisisStatus.Active && c.District == district)
                .Select(c => c.Id)
                .FirstOrDefaultAsync(ct);
            if (matched != Guid.Empty) return matched;
        }

        var first = await _db.CrisisEvents
            .Where(c => c.Status == CrisisStatus.Active)
            .OrderByDescending(c => c.StartedAtUtc)
            .Select(c => c.Id)
            .FirstOrDefaultAsync(ct);

        if (first != Guid.Empty) return first;

        return await _db.CrisisEvents.Select(c => c.Id).FirstOrDefaultAsync(ct);
    }

    public async Task<HouseholdProfile?> GetHouseholdByIdAsync(Guid householdId, CancellationToken ct = default)
        => await _db.HouseholdProfiles.AsNoTracking().FirstOrDefaultAsync(h => h.Id == householdId, ct);
}

/// <summary>
/// EF Core implementation of IRequestEvidenceRepository.
/// </summary>
public class RequestEvidenceRepository : IRequestEvidenceRepository
{
    private readonly AppDbContext _db;
    public RequestEvidenceRepository(AppDbContext db) => _db = db;

    public async Task<RequestEvidence?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.RequestEvidences.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<List<RequestEvidence>> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default)
        => await _db.RequestEvidences
            .Where(x => x.RequestId == requestId)
            .OrderBy(x => x.UploadedAtUtc)
            .ToListAsync(ct);

    public async Task AddAsync(RequestEvidence evidence, CancellationToken ct = default)
        => await _db.RequestEvidences.AddAsync(evidence, ct);
}

/// <summary>
/// EF Core implementation of IRequestHistoryRepository.
/// </summary>
public class RequestHistoryRepository : IRequestHistoryRepository
{
    private readonly AppDbContext _db;
    public RequestHistoryRepository(AppDbContext db) => _db = db;

    public async Task<List<RequestHistory>> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default)
        => await _db.RequestHistories
            .Where(x => x.RequestId == requestId)
            .OrderBy(x => x.TimestampUtc)
            .ToListAsync(ct);

    public async Task AddAsync(RequestHistory history, CancellationToken ct = default)
        => await _db.RequestHistories.AddAsync(history, ct);
}

/// <summary>
/// EF Core implementation of IDuplicateCandidateRepository.
/// </summary>
public class DuplicateCandidateRepository : IDuplicateCandidateRepository
{
    private readonly AppDbContext _db;
    public DuplicateCandidateRepository(AppDbContext db) => _db = db;

    public async Task<DuplicateCandidate?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.DuplicateCandidates.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<DuplicateCandidate?> GetPairAsync(Guid requestId, Guid candidateRequestId, CancellationToken ct = default)
        => await _db.DuplicateCandidates.FirstOrDefaultAsync(x =>
            (x.RequestId == requestId && x.CandidateRequestId == candidateRequestId) ||
            (x.RequestId == candidateRequestId && x.CandidateRequestId == requestId), ct);

    public async Task<List<DuplicateCandidate>> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default)
        => await _db.DuplicateCandidates
            .Where(x => x.RequestId == requestId || x.CandidateRequestId == requestId)
            .ToListAsync(ct);

    public async Task AddAsync(DuplicateCandidate candidate, CancellationToken ct = default)
        => await _db.DuplicateCandidates.AddAsync(candidate, ct);

    public Task UpdateAsync(DuplicateCandidate candidate, CancellationToken ct = default)
    {
        _db.DuplicateCandidates.Update(candidate);
        return Task.CompletedTask;
    }
}

/// <summary>
/// EF Core implementation of IAiRecommendationRepository.
/// </summary>
public class AiRecommendationRepository : IAiRecommendationRepository
{
    private readonly AppDbContext _db;
    public AiRecommendationRepository(AppDbContext db) => _db = db;

    public async Task<AiRecommendation?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.AiRecommendations.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<AiRecommendation?> GetLatestByRequestIdAsync(Guid requestId, CancellationToken ct = default)
        => await _db.AiRecommendations
            .Where(x => x.RequestId == requestId && x.Type == AiRecommendationType.Priority)
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

    public async Task<string?> GetRequestOutboxAiStateAsync(Guid requestId, CancellationToken ct = default)
    {
        var idStr = requestId.ToString();
        var msg = await _db.OutboxMessages
            .AsNoTracking()
            .Where(m => m.Type == "RequestSubmitted" && m.PayloadJson.Contains(idStr))
            .OrderByDescending(m => m.OccurredAtUtc)
            .FirstOrDefaultAsync(ct);

        if (msg == null) return null;
        if (msg.ProcessedAtUtc == null) return msg.AttemptCount >= 5 && !string.IsNullOrWhiteSpace(msg.LastError) ? "failed" : "analysing";
        return !string.IsNullOrWhiteSpace(msg.LastError) ? "failed" : null;
    }

    public async Task<List<AiRecommendation>> ListAsync(
        Guid? requestId,
        RecommendationStatus? status,
        AiRecommendationType? type,
        CancellationToken ct = default)
    {
        var q = _db.AiRecommendations.AsQueryable();

        if (requestId.HasValue)
            q = q.Where(x => x.RequestId == requestId.Value);

        if (status.HasValue)
            q = q.Where(x => x.Status == status.Value);

        if (type.HasValue)
            q = q.Where(x => x.Type == type.Value);

        return await q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task AddAsync(AiRecommendation recommendation, CancellationToken ct = default)
        => await _db.AiRecommendations.AddAsync(recommendation, ct);

    public Task UpdateAsync(AiRecommendation recommendation, CancellationToken ct = default)
    {
        _db.AiRecommendations.Update(recommendation);
        return Task.CompletedTask;
    }

    public async Task<(int Total, int Approved, int Modified, int Rejected, int Deferred, decimal AvgConfidence, int FallbackCount)> GetStatsAsync(CancellationToken ct = default)
    {
        int total = await _db.AiRecommendations.CountAsync(ct);
        int approved = await _db.AiRecommendations.CountAsync(x => x.Status == RecommendationStatus.Approved, ct);
        int modified = await _db.AiRecommendations.CountAsync(x => x.Status == RecommendationStatus.Modified, ct);
        int rejected = await _db.AiRecommendations.CountAsync(x => x.Status == RecommendationStatus.Rejected, ct);
        int deferred = await _db.AiRecommendations.CountAsync(x => x.Status == RecommendationStatus.Deferred, ct);
        int fallbackCount = await _db.AiRecommendations.CountAsync(x => x.IsFallbackRule, ct);
        decimal avgConfidence = total > 0 ? (await _db.AiRecommendations.AverageAsync(x => (double)x.ConfidenceScore, ct).ContinueWith(t => (decimal)t.Result)) : 0m;

        return (total, approved, modified, rejected, deferred, avgConfidence, fallbackCount);
    }
}

/// <summary>
/// EF Core implementation of IHumanDecisionRepository.
/// </summary>
public class HumanDecisionRepository : IHumanDecisionRepository
{
    private readonly AppDbContext _db;
    public HumanDecisionRepository(AppDbContext db) => _db = db;

    public async Task<HumanDecision?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _db.HumanDecisions.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<HumanDecision?> GetByRecommendationIdAsync(Guid recommendationId, CancellationToken ct = default)
        => await _db.HumanDecisions.FirstOrDefaultAsync(x => x.AiRecommendationId == recommendationId, ct);

    public async Task AddAsync(HumanDecision decision, CancellationToken ct = default)
        => await _db.HumanDecisions.AddAsync(decision, ct);
}

/// <summary>
/// EF Core implementation of IAssistanceFeedbackRepository.
/// </summary>
public class AssistanceFeedbackRepository : IAssistanceFeedbackRepository
{
    private readonly AppDbContext _db;
    public AssistanceFeedbackRepository(AppDbContext db) => _db = db;

    public async Task<AssistanceFeedback?> GetByRequestIdAsync(Guid requestId, CancellationToken ct = default)
        => await _db.AssistanceFeedbacks.FirstOrDefaultAsync(x => x.RequestId == requestId, ct);

    public async Task AddAsync(AssistanceFeedback feedback, CancellationToken ct = default)
        => await _db.AssistanceFeedbacks.AddAsync(feedback, ct);
}

/// <summary>
/// EF Core implementation of IAuditEventRepository.
/// </summary>
public class AuditEventRepository : IAuditEventRepository
{
    private readonly AppDbContext _db;
    public AuditEventRepository(AppDbContext db) => _db = db;

    public async Task<(List<AuditEvent> Items, int TotalCount)> ListAiAuditsAsync(
        Guid? userId,
        string? action,
        DateTime? from,
        DateTime? to,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var q = _db.AuditEvents.Where(x => x.IsAiRelated);

        if (userId.HasValue)
            q = q.Where(x => x.ActorUserId == userId.Value);

        if (!string.IsNullOrWhiteSpace(action))
            q = q.Where(x => x.Action.Contains(action));

        if (from.HasValue)
            q = q.Where(x => x.TimestampUtc >= from.Value);

        if (to.HasValue)
            q = q.Where(x => x.TimestampUtc <= to.Value);

        int totalCount = await q.CountAsync(ct);

        int skip = Math.Max(0, (page - 1) * pageSize);
        var items = await q.OrderByDescending(x => x.TimestampUtc).Skip(skip).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task AddAsync(AuditEvent auditEvent, CancellationToken ct = default)
        => await _db.AuditEvents.AddAsync(auditEvent, ct);
}
