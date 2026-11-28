using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Requests;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Requests;

/// <summary>
/// Human-in-the-Loop (HITL) Decision Service ensuring zero automated AI execution
/// without authorized human oversight and immutable auditing.
/// </summary>
public class AiDecisionService : IAiDecisionService
{
    private readonly IAiRecommendationRepository _aiRepo;
    private readonly IHumanDecisionRepository _decisionRepo;
    private readonly IAssistanceRequestRepository _requestRepo;
    private readonly IAuditEventRepository _auditRepo;
    private readonly IAuditService _auditService;
    private readonly IAiProvider _aiProvider;
    private readonly IOutbox _outbox;
    private readonly IUnitOfWork _uow;
    private readonly IAiRuntimeConfig? _runtimeConfig;
    private readonly IAiDiagnosticsService? _diagnostics;

    public AiDecisionService(
        IAiRecommendationRepository aiRepo,
        IHumanDecisionRepository decisionRepo,
        IAssistanceRequestRepository requestRepo,
        IAuditEventRepository auditRepo,
        IAuditService auditService,
        IAiProvider aiProvider,
        IOutbox outbox,
        IUnitOfWork uow,
        IAiRuntimeConfig? runtimeConfig = null,
        IAiDiagnosticsService? diagnostics = null)
    {
        _aiRepo = aiRepo;
        _decisionRepo = decisionRepo;
        _requestRepo = requestRepo;
        _auditRepo = auditRepo;
        _auditService = auditService;
        _aiProvider = aiProvider;
        _outbox = outbox;
        _uow = uow;
        _runtimeConfig = runtimeConfig;
        _diagnostics = diagnostics;
    }

    public async Task<IReadOnlyList<AiRecommendationDto>> GetRecommendationsAsync(
        Guid? requestId,
        string? status,
        string? type,
        CancellationToken ct = default)
    {
        RecommendationStatus? recStatus = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<RecommendationStatus>(status, true, out var parsedStatus))
        {
            recStatus = parsedStatus;
        }

        AiRecommendationType? recType = null;
        if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse<AiRecommendationType>(type, true, out var parsedType))
        {
            recType = parsedType;
        }

        var items = await _aiRepo.ListAsync(requestId, recStatus, recType, ct);
        return items.Select(r => AiTriageHelper.ToDto(r)).ToList();
    }

    public async Task<AiRecommendationDto> GetRecommendationByIdAsync(Guid id, CancellationToken ct = default)
    {
        var r = await _aiRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "AI recommendation not found.");

        return AiTriageHelper.ToDto(r);
    }

    public async Task<HumanDecisionDto> MakeDecisionAsync(
        Guid recommendationId,
        DecisionRequestDto dto,
        Guid userId,
        string userName,
        UserRole userRole,
        CancellationToken ct = default)
    {
        var recommendation = await _aiRepo.GetByIdAsync(recommendationId, ct)
            ?? throw new AppException(404, "AI recommendation not found.");

        if (recommendation.Status != RecommendationStatus.Pending)
        {
            throw new AppException(409, $"This AI recommendation has already been decided ({recommendation.Status}).");
        }

        if (!Enum.TryParse<DecisionType>(dto.Decision, true, out var decisionType))
        {
            throw new AppException(400, $"Invalid decision type: '{dto.Decision}'. Must be Approve, Modify, Reject, or Defer.");
        }

        AssistanceRequest? targetRequest = null;
        if (recommendation.RequestId.HasValue)
        {
            targetRequest = await _requestRepo.GetByIdAsync(recommendation.RequestId.Value, ct);
        }

        // Re-check critical actions inside service:
        // Critical decisions (Critical urgency, merge, close) require EmergencyCoordinator
        bool isCritical = (targetRequest != null && targetRequest.DeclaredPriority == Priority.Critical)
                       || recommendation.SuggestedValue.Equals("critical", StringComparison.OrdinalIgnoreCase)
                       || (dto.FinalPriority != null && dto.FinalPriority.Equals("critical", StringComparison.OrdinalIgnoreCase))
                       || recommendation.Type == AiRecommendationType.DuplicateDetection;

        if (isCritical && userRole != UserRole.EmergencyCoordinator && userRole != UserRole.SystemAdmin)
        {
            throw new AppException(403, "Critical AI decisions require Emergency Coordinator role authorization.");
        }

        decimal recUrgencyScore = AiTriageHelper.ExtractUrgencyScore(recommendation);

        // Update recommendation status
        recommendation.Status = decisionType switch
        {
            DecisionType.Approve => RecommendationStatus.Approved,
            DecisionType.Modify => RecommendationStatus.Modified,
            DecisionType.Reject => RecommendationStatus.Rejected,
            _ => RecommendationStatus.Deferred
        };
        await _aiRepo.UpdateAsync(recommendation, ct);

        // Record HumanDecision entity
        string finalVal = dto.FinalValue ?? dto.FinalPriority ?? recommendation.SuggestedValue;
        var decision = new HumanDecision
        {
            AiRecommendationId = recommendation.Id,
            Decision = decisionType,
            DecidedByUserId = userId,
            DecidedByRole = userRole.ToString(),
            FinalValue = finalVal,
            Reason = dto.Reason,
            DecidedAtUtc = DateTime.UtcNow
        };
        await _decisionRepo.AddAsync(decision, ct);

        // ONLY apply AI recommendation effect when HumanDecision is Approve or Modify (prevent unauthorized automation)
        if (targetRequest != null)
        {
            if (decisionType == DecisionType.Approve)
            {
                if (recommendation.Type == AiRecommendationType.Priority)
                {
                    if (Enum.TryParse<Priority>(recommendation.SuggestedValue, true, out var recPriority))
                    {
                        targetRequest.Priority = recPriority;
                    }
                    targetRequest.PriorityScore = recUrgencyScore;
                    targetRequest.UpdatedAtUtc = DateTime.UtcNow;
                    await _requestRepo.UpdateAsync(targetRequest, ct);
                }
                else if (recommendation.Type == AiRecommendationType.Classification)
                {
                    if (Enum.TryParse<RequestCategory>(recommendation.SuggestedValue, true, out var recCat))
                    {
                        targetRequest.Category = recCat;
                        targetRequest.UpdatedAtUtc = DateTime.UtcNow;
                        await _requestRepo.UpdateAsync(targetRequest, ct);
                    }
                }
            }
            else if (decisionType == DecisionType.Modify)
            {
                if (!string.IsNullOrWhiteSpace(dto.FinalPriority) && Enum.TryParse<Priority>(dto.FinalPriority, true, out var finalPrio))
                {
                    targetRequest.Priority = finalPrio;
                }
                if (dto.FinalUrgencyScore.HasValue)
                {
                    targetRequest.PriorityScore = dto.FinalUrgencyScore.Value;
                }
                targetRequest.UpdatedAtUtc = DateTime.UtcNow;
                await _requestRepo.UpdateAsync(targetRequest, ct);
            }
        }

        // Immutable AuditEvent logging for governance
        var audit = new AuditEvent
        {
            ActorUserId = userId,
            ActorName = userName,
            ActorRole = userRole.ToString(),
            IsAiRelated = true,
            Action = $"AiDecision:{decisionType}",
            EntityType = "AiRecommendation",
            EntityId = recommendation.Id.ToString(),
            Details = $"Action: {decisionType}. Rec: {recommendation.SuggestedValue} (score: {recUrgencyScore:0}, conf: {recommendation.ConfidenceScore:P0}). Final: {finalVal}. Reason: {dto.Reason}",
            OriginalValue = recommendation.SuggestedValue,
            NewValue = finalVal,
            TimestampUtc = DateTime.UtcNow
        };
        await _auditRepo.AddAsync(audit, ct);

        // Enqueue event via IOutbox
        await _outbox.EnqueueAsync(
            EventTypes.AiDecisionMade,
            new AiDecisionMadeEvent(recommendation.RequestId ?? Guid.Empty, recommendation.Id, decisionType.ToString(), userId, userRole.ToString(), DateTime.UtcNow),
            null, ct);

        // Atomic transaction commit
        await _uow.SaveChangesAsync(ct);

        return new HumanDecisionDto(
            decision.Id,
            recommendation.RequestId ?? Guid.Empty,
            recommendation.Id,
            decisionType.ToString().ToLowerInvariant(),
            userId,
            userName,
            userRole.ToString().ToLowerInvariant(),
            recommendation.SuggestedValue.ToLowerInvariant(),
            finalVal.ToLowerInvariant(),
            recUrgencyScore,
            dto.FinalUrgencyScore ?? recUrgencyScore,
            dto.Reason,
            decision.DecidedAtUtc);
    }

    public async Task<PagedResult<AuditEventDto>> GetAiAuditsAsync(
        AiAuditFilterParams filters,
        CancellationToken ct = default)
    {
        var (items, totalCount) = await _auditRepo.ListAiAuditsAsync(
            filters.UserId,
            filters.Action,
            filters.From,
            filters.To,
            filters.Page,
            filters.PageSize,
            ct);

        var dtos = items.Select(a => new AuditEventDto(
            a.Id,
            a.TimestampUtc,
            a.ActorUserId,
            a.ActorName,
            a.ActorRole,
            a.IsAiRelated,
            a.Action,
            a.EntityType,
            a.EntityId,
            a.Details,
            a.OriginalValue,
            a.NewValue)).ToList();

        return new PagedResult<AuditEventDto>(dtos, totalCount, filters.Page, filters.PageSize);
    }

    public async Task<AiStatsDto> GetAiStatsAsync(CancellationToken ct = default)
    {
        var (total, approved, modified, rejected, deferred, avgConfidence, fallbackCount) = await _aiRepo.GetStatsAsync(ct);

        int decided = approved + modified + rejected;
        decimal overrideRate = decided > 0 ? (decimal)(modified + rejected) / decided * 100m : 0m;

        return new AiStatsDto(
            total,
            approved,
            modified,
            rejected,
            deferred,
            Math.Round(overrideRate, 2),
            Math.Round(avgConfidence * 100m, 1),
            fallbackCount);
    }

    public async Task<AiRecommendationDto> AnalyzeRequestRealtimeAsync(
        Guid requestId,
        CancellationToken ct = default)
    {
        var req = await _requestRepo.GetByIdAsync(requestId, ct)
            ?? throw new AppException(404, $"Assistance request {requestId} not found.");

        HouseholdProfile? household = null;
        if (req.HouseholdProfileId.HasValue)
        {
            household = await _requestRepo.GetHouseholdByIdAsync(req.HouseholdProfileId.Value, ct);
        }

        var input = AiTriageHelper.BuildInput(req, household);
        var result = await _aiProvider.AnalyzeRequestAsync(input, ct);

        var outputJson = result.RawOutputJson ?? System.Text.Json.JsonSerializer.Serialize(new
        {
            urgencyScore = result.PriorityScore,
            priority = result.RecommendedPriority,
            confidence = result.Confidence,
            category = result.RecommendedCategory,
            rationale = result.Rationale,
            isLikelySpam = result.IsLikelySpam,
            missingInformation = result.MissingInformation ?? Array.Empty<string>(),
            isFallback = result.IsFallback,
            fallbackReason = result.FallbackReason
        });

        var defaultModel = _runtimeConfig?.Options.Model ?? "gemini-3.8-flash";
        var rec = new AiRecommendation
        {
            Type = AiRecommendationType.Priority,
            TargetEntityType = "AssistanceRequest",
            TargetEntityId = req.Id,
            RequestId = req.Id,
            ModelName = result.ModelName ?? (result.IsFallback ? "HeuristicPriorityEngine" : defaultModel),
            ModelVersion = result.ModelVersion ?? (result.IsFallback ? "v1.0-rules" : "gemini-v1beta"),
            InputSummary = $"People: {input.HouseholdSize ?? input.PeopleAffected}, Category: {req.Category}, District: {req.District ?? "Unknown"}",
            OutputJson = outputJson,
            SuggestedValue = result.RecommendedPriority,
            ConfidenceScore = result.Confidence,
            Rationale = result.Rationale,
            IsFallbackRule = result.IsFallback,
            Status = RecommendationStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _aiRepo.AddAsync(rec, ct);

        if (result.IsLikelySpam && !req.IsFlaggedSuspicious)
        {
            req.IsFlaggedSuspicious = true;
            req.SuspiciousReason = "Flagged by AI triage as likely spam or prompt injection attempt.";
            req.UpdatedAtUtc = DateTime.UtcNow;
            await _requestRepo.UpdateAsync(req, ct);
        }

        await _auditRepo.AddAsync(new AuditEvent
        {
            IsAiRelated = true,
            Action = "AiTriageRealtime",
            EntityType = "AssistanceRequest",
            EntityId = req.Id.ToString(),
            Details = $"Real-time AI triage via {rec.ModelName}: {rec.SuggestedValue} (score {result.PriorityScore:0}, conf {rec.ConfidenceScore * 100m:F0}%, fallback={rec.IsFallbackRule})",
            NewValue = rec.SuggestedValue,
            TimestampUtc = DateTime.UtcNow
        }, ct);
        await _uow.SaveChangesAsync(ct);

        return AiTriageHelper.ToDto(rec, result.PriorityScore);
    }

    public Task<AiHealthDto> GetHealthAsync(CancellationToken ct = default)
    {
        var opts = _runtimeConfig?.Options ?? new GeminiOptions();
        bool keyPresent = _runtimeConfig?.ApiKeyPresent ?? false;
        string model = string.IsNullOrWhiteSpace(opts.Model) ? "gemini-3.8-flash" : opts.Model;
        var snap = _diagnostics?.GetSnapshot();

        return Task.FromResult(new AiHealthDto(
            GeminiEnabled: opts.Enabled,
            ApiKeyPresent: keyPresent,
            Model: model,
            LastSuccessUtc: snap?.LastSuccessUtc,
            LastErrorUtc: snap?.LastErrorUtc,
            LastErrorMessage: snap?.LastErrorMessage,
            CallsLastHour: snap?.CallsLastHour ?? 0,
            FallbackCountLastHour: snap?.FallbackCountLastHour ?? 0,
            AverageLatencyMs: snap?.AverageLatencyMs ?? 0d));
    }
}
