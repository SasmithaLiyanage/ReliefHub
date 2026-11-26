using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Logistics;

// ============================================================
//  Module C Domain Event Payloads (Allocations & Shortages)
// ============================================================

/// <summary>Allocation and shortage domain event type constants (Observer pattern).</summary>
public static class AllocationEventTypes
{
    public const string AiRecommendationCreated = "AiRecommendationCreated";
    public const string AiDecisionMade          = "AiDecisionMade";
    public const string RequestStatusChanged    = "RequestStatusChanged";
    public const string AllocationCreated       = "AllocationCreated";
    public const string AllocationStatusChanged = "AllocationStatusChanged";
    public const string ShortageDetected        = "ShortageDetected";
}

/// <summary>
/// Standardized domain event payload preserving <c>ShortageDetected</c> alert details
/// aligned with <c>docs/api-contract.md</c> (<c>{ resourceType, requestIds[] }</c>).
/// </summary>
public record ShortageDetectedEventPayload(
    Guid ResourceTypeId,
    string ResourceType,
    IReadOnlyList<Guid> RequestIds,
    decimal TotalShortageQuantity,
    DateTime DetectedAtUtc);

/// <summary>
/// Serialized proposal snapshot stored inside <see cref="AiRecommendation.OutputJson"/>
/// so HITL approval can deterministically inspect proposed segments and remaining demand.
/// </summary>
internal record StoredAllocationProposalSnapshot(
    Guid RequestId,
    Guid ResourceTypeId,
    string Unit,
    decimal RequestedQuantity,
    bool HasShortage,
    IReadOnlyList<RankedResourceMatchDto> RankedMatches,
    IReadOnlyList<ShortageAlternativeDto> Alternatives);

// ============================================================
//  Phase 3.5 – AllocationService
// ============================================================

/// <summary>
/// Strategy + Repository + Observer pattern: Single-owner application service orchestrating
/// resource allocation proposals (<see cref="IAllocationStrategy"/> + <see cref="IMapService"/>),
/// Human-in-the-Loop (HITL) recommendation approvals with atomic transaction boundaries,
/// priority-ordered shortage resolution (<see cref="ShortageResolver"/>), and allocation lifecycle
/// transitions including stock reservation, consumption, and release.
/// <para>
/// <b>Single-owner policy:</b> All allocation-driven stock consumption (<c>ConsumeStockInTransactionAsync</c>)
/// and release (<c>ReleaseStockInTransactionAsync</c>) execute exclusively through this service so future
/// <c>DispatchService</c> (Phase 3.6) delegates delivery/failure handling here without duplicate mutations.
/// </para>
/// <para>
/// <b>Module B HITL coordination:</b> <c>AiDecisionService.MakeDecisionAsync</c> in Module B only handles
/// <c>Priority</c> and <c>Classification</c> recommendations; Module C handles <c>ResourceMatch</c> HITL
/// approvals in <see cref="DecideRecommendationAsync"/> without modifying Module B files.
/// </para>
/// <para>
/// Publishes transactional Outbox domain events (<c>AiRecommendationCreated</c>, <c>AiDecisionMade</c>,
/// <c>AllocationCreated</c>, <c>AllocationStatusChanged</c>, <c>RequestStatusChanged</c>, and
/// <c>ShortageDetected</c>) alongside <see cref="IAuditService"/> records inside <see cref="IUnitOfWork"/> transactions.
/// </para>
/// </summary>
public class AllocationService : IAllocationService
{
    private const int DefaultMaxRetries = 3;
    private const string ConcurrencyConflictPrefix = "Concurrency conflict:";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IResourceAllocationRepository _allocationRepo;
    private readonly IInventoryRepository          _inventoryRepo;
    private readonly IWarehouseRepository          _warehouseRepo;
    private readonly IResourceTypeRepository       _resourceTypeRepo;
    private readonly IDispatchRecordRepository     _dispatchRepo;
    private readonly ILogisticsContextRepository   _contextRepo;
    private readonly IAssistanceRequestRepository  _requestRepo;
    private readonly IRequestHistoryRepository     _historyRepo;
    private readonly IAiRecommendationRepository   _aiRepo;
    private readonly IHumanDecisionRepository      _decisionRepo;
    private readonly IUserRepository               _userRepo;
    private readonly IInventoryService             _inventoryService;
    private readonly IAllocationStrategy           _allocationStrategy;
    private readonly ShortageResolver              _shortageResolver;
    private readonly IMapService                   _mapService;
    private readonly IUnitOfWork                   _uow;
    private readonly IAuditService                 _auditService;
    private readonly IOutbox                       _outbox;
    private readonly AllocationScoringWeights      _defaultWeights;

    /// <summary>Initialises <see cref="AllocationService"/> with all required dependencies.</summary>
    public AllocationService(
        IResourceAllocationRepository allocationRepo,
        IInventoryRepository          inventoryRepo,
        IWarehouseRepository          warehouseRepo,
        IResourceTypeRepository       resourceTypeRepo,
        IDispatchRecordRepository     dispatchRepo,
        ILogisticsContextRepository   contextRepo,
        IAssistanceRequestRepository  requestRepo,
        IRequestHistoryRepository     historyRepo,
        IAiRecommendationRepository   aiRepo,
        IHumanDecisionRepository      decisionRepo,
        IUserRepository               userRepo,
        IInventoryService             inventoryService,
        IAllocationStrategy           allocationStrategy,
        ShortageResolver              shortageResolver,
        IMapService                   mapService,
        IUnitOfWork                   uow,
        IAuditService                 auditService,
        IOutbox                       outbox,
        AllocationScoringWeights?     defaultWeights = null)
    {
        _allocationRepo     = allocationRepo;
        _inventoryRepo      = inventoryRepo;
        _warehouseRepo      = warehouseRepo;
        _resourceTypeRepo   = resourceTypeRepo;
        _dispatchRepo       = dispatchRepo;
        _contextRepo        = contextRepo;
        _requestRepo        = requestRepo;
        _historyRepo        = historyRepo;
        _aiRepo             = aiRepo;
        _decisionRepo       = decisionRepo;
        _userRepo           = userRepo;
        _inventoryService   = inventoryService;
        _allocationStrategy = allocationStrategy;
        _shortageResolver   = shortageResolver;
        _mapService         = mapService;
        _uow                = uow;
        _auditService       = auditService;
        _outbox             = outbox;
        _defaultWeights     = defaultWeights ?? new AllocationScoringWeights();
    }

    // ================================================================
    //  1. Allocation Proposal (POST /api/logistics/allocations/propose)
    // ================================================================

    /// <summary>
    /// Evaluates eligible active depots for an explicit <c>ResourceTypeId</c> and <c>RequestedQuantity</c>
    /// (with canonical <c>Unit</c> validation) using <see cref="IAllocationStrategy"/>, real
    /// <see cref="HouseholdProfile"/> vulnerability data, and <see cref="IMapService"/> (with
    /// <see cref="GeoDistance"/> fallback). Persists a <c>Pending</c> <see cref="AiRecommendation"/>
    /// (<c>ResourceMatch</c>) without reserving stock.
    /// </summary>
    public async Task<AllocationProposalResultDto> ProposeAsync(
        ProposeAllocationRequest request,
        Guid actorId,
        UserRole actorRole,
        AllocationScoringWeights? weights = null,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (request.RequestId == Guid.Empty)
            throw new AppException(422, "A valid RequestId is required.");

        if (request.ResourceTypeId == Guid.Empty)
            throw new AppException(422, "A valid ResourceTypeId is required.");

        if (request.RequestedQuantity <= 0m)
            throw new AppException(422,
                "RequestedQuantity is required and must be greater than zero. " +
                "HouseholdSize is not assumed as a resource quantity.");

        if (request.MaxCandidates is < 1 or > 10)
            throw new AppException(422, "MaxCandidates must be between 1 and 10.");

        var assistanceRequest = await _requestRepo.GetByIdAsync(request.RequestId, ct)
            ?? throw new AppException(404, $"Assistance request '{request.RequestId}' was not found.");

        EnsureRequestAllowsAllocationProposal(assistanceRequest);

        var resourceType = await _resourceTypeRepo.GetByIdAsync(request.ResourceTypeId, ct)
            ?? throw new AppException(404, $"Resource type '{request.ResourceTypeId}' was not found.");

        ValidateResourceUnit(resourceType, request.Unit);

        HouseholdProfile? householdProfile = assistanceRequest.HouseholdProfileId.HasValue
            ? await _contextRepo.GetHouseholdProfileByIdAsync(assistanceRequest.HouseholdProfileId.Value, ct)
            : null;

        Guid? crisisScope = assistanceRequest.CrisisEventId == Guid.Empty
            ? null
            : assistanceRequest.CrisisEventId;

        var activeWarehouses = await _warehouseRepo.GetActiveDepotsAsync(crisisScope, ct);
        var warehouseById    = activeWarehouses.Where(w => w.IsActive).ToDictionary(w => w.Id);

        var routeCache       = new Dictionary<Guid, (decimal DistanceKm, int Minutes)>();
        var activeAllocCache = new Dictionary<Guid, int>();
        var candidates       = new List<WarehouseCandidateStock>();

        var stockItems = await _inventoryRepo.GetAvailableStockByResourceTypeAsync(resourceType.Id, crisisScope, ct);
        foreach (var item in stockItems)
        {
            if (!warehouseById.TryGetValue(item.WarehouseId, out var warehouse))
                continue;

            if (item.QuantityAvailable <= 0m)
                continue;

            var (distKm, mins) = await ComputeRouteMetricsAsync(assistanceRequest, warehouse, routeCache, ct);

            if (!activeAllocCache.TryGetValue(warehouse.Id, out int activeAllocCount))
            {
                activeAllocCount = await _allocationRepo.GetActiveAllocationsCountAsync(warehouse.Id, ct);
                activeAllocCache[warehouse.Id] = activeAllocCount;
            }

            candidates.Add(new WarehouseCandidateStock(
                Warehouse:                warehouse,
                InventoryItem:            item,
                ResourceType:             resourceType,
                DistanceKm:               distKm,
                EstimatedDeliveryMinutes: mins,
                ActiveAllocationsCount:   activeAllocCount));
        }

        // Factor existing request allocations so proposals target remaining demand cleanly
        var existingAllocations   = await _allocationRepo.GetByRequestIdAsync(assistanceRequest.Id, ct);
        decimal alreadyAllocated   = SumActiveOrFulfilledQuantity(existingAllocations);
        decimal remainingDemand    = Math.Max(0m, request.RequestedQuantity - alreadyAllocated);

        if (remainingDemand <= 0m)
            throw new AppException(409,
                $"Request '{assistanceRequest.ReferenceNumber}' already has {alreadyAllocated:0.##} units allocated " +
                $"against requested quantity {request.RequestedQuantity:0.##}.");

        var effectiveWeights = weights ?? request.Weights ?? _defaultWeights;
        var evalContext = new AllocationRequestEvaluationContext(
            Request:           assistanceRequest,
            HouseholdProfile:  householdProfile,
            RequestedQuantity: remainingDemand,
            CandidateDepots:   candidates.AsReadOnly(),
            Weights:           effectiveWeights);

        var strategyResult = _allocationStrategy.EvaluateAllocations(evalContext);

        decimal remainingToMatch = remainingDemand;
        var rankedMatches        = new List<RankedResourceMatchDto>();

        foreach (var candidate in strategyResult.RankedCandidates.Take(request.MaxCandidates))
        {
            decimal matchedQty = remainingToMatch > 0m
                ? Math.Min(candidate.AvailableQuantity, remainingToMatch)
                : 0m;
            remainingToMatch = Math.Max(0m, remainingToMatch - matchedQty);

            rankedMatches.Add(new RankedResourceMatchDto(
                ResourceId:            candidate.InventoryItemId,
                ResourceName:          candidate.ResourceName,
                DepotId:               candidate.WarehouseId,
                DepotName:             candidate.WarehouseName,
                AvailableQuantity:     candidate.AvailableQuantity,
                AllocatedQuantity:     matchedQty, // advisory recommendation only — NOT reserved
                DistanceKm:            candidate.DistanceKm,
                EstimatedDeliveryMins: candidate.EstimatedDeliveryMins,
                TotalScore:            candidate.TotalScore,
                Constraints:           candidate.Constraints,
                Rationale:             candidate.Rationale,
                Unit:                  resourceType.Unit));
        }

        decimal totalMatchedAcrossRanked = rankedMatches.Sum(m => m.AllocatedQuantity);
        bool hasShortage = strategyResult.IsShortage || totalMatchedAcrossRanked < remainingDemand;

        IReadOnlyList<ShortageAlternativeDto> alternatives = Array.Empty<ShortageAlternativeDto>();
        if (hasShortage)
        {
            var resolverResult = _shortageResolver.Resolve(
                resourceTypeId:   resourceType.Id,
                resourceTypeName: resourceType.Name,
                requests: new[]
                {
                    new ShortageResolverRequest
                    {
                        RequestId         = assistanceRequest.Id,
                        RequestedQuantity = remainingDemand,
                        PriorityScore     = EffectivePriorityScore(assistanceRequest),
                        ReferenceLabel    = assistanceRequest.ReferenceNumber,
                        CandidateDepots   = candidates.AsReadOnly(),
                        AssistanceRequest = assistanceRequest,
                        HouseholdProfile  = householdProfile,
                        ScoringWeights    = effectiveWeights,
                    }
                });

            if (resolverResult.Outcomes.Count > 0)
                alternatives = resolverResult.Outcomes[0].ProposedAlternatives;
        }

        var snapshot = new StoredAllocationProposalSnapshot(
            RequestId:         assistanceRequest.Id,
            ResourceTypeId:    resourceType.Id,
            Unit:              resourceType.Unit,
            RequestedQuantity: request.RequestedQuantity,
            HasShortage:       hasShortage,
            RankedMatches:     rankedMatches.AsReadOnly(),
            Alternatives:      alternatives);

        var top = rankedMatches.FirstOrDefault();
        var now = DateTime.UtcNow;

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var recommendation = new AiRecommendation
            {
                Type             = AiRecommendationType.ResourceMatch,
                TargetEntityType = "AssistanceRequest",
                TargetEntityId   = assistanceRequest.Id,
                RequestId        = assistanceRequest.Id,
                ModelName        = "ReliefHub-MultiConstraintAllocationStrategy",
                ModelVersion     = "v1.0",
                InputSummary     = $"Request {assistanceRequest.ReferenceNumber}, Resource={resourceType.Name} ({resourceType.Unit}), RemainingDemand={remainingDemand:0.##}/{request.RequestedQuantity:0.##}",
                OutputJson       = JsonSerializer.Serialize(snapshot, JsonOptions),
                SuggestedValue   = top?.ResourceId.ToString() ?? string.Empty,
                ConfidenceScore  = top is null ? 0m : Math.Round(Math.Clamp(top.TotalScore / 100m, 0m, 1m), 4),
                Rationale        = strategyResult.OverallSummary,
                IsFallbackRule   = true,
                Status           = RecommendationStatus.Pending,
                CreatedAtUtc     = now,
            };

            await _aiRepo.AddAsync(recommendation, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "ALLOCATION_PROPOSAL_CREATED", "AiRecommendation", recommendation.Id.ToString(),
                $"Generated resource allocation proposal for {assistanceRequest.ReferenceNumber}: {resourceType.Name} ({remainingDemand:0.##} {resourceType.Unit}), {rankedMatches.Count} match(es), shortage={hasShortage}.",
                newValue: recommendation.SuggestedValue,
                isAiRelated: true,
                ct: innerCt);

            await _outbox.EnqueueAsync(
                AllocationEventTypes.AiRecommendationCreated,
                new
                {
                    recommendationId = recommendation.Id,
                    requestId        = assistanceRequest.Id,
                    type             = "ResourceMatch",
                    priority         = assistanceRequest.Priority.ToString().ToLowerInvariant(),
                    confidence       = recommendation.ConfidenceScore,
                    isFallback       = recommendation.IsFallbackRule,
                },
                $"ai-rec-created:{recommendation.Id}:{Guid.NewGuid():N}",
                innerCt);

            if (hasShortage)
            {
                await EnqueueShortageDetectedEventAsync(
                    resourceType.Id,
                    resourceType.Name,
                    new[] { assistanceRequest.Id },
                    Math.Max(0m, remainingDemand - totalMatchedAcrossRanked),
                    innerCt);
            }

            await _uow.SaveChangesAsync(innerCt);

            return new AllocationProposalResultDto(
                RequestId:              assistanceRequest.Id,
                RequestReferenceNumber: assistanceRequest.ReferenceNumber,
                AiRecommendationId:     recommendation.Id,
                HasShortage:            hasShortage,
                RequestedQuantity:      remainingDemand,
                TotalMatchedQuantity:   totalMatchedAcrossRanked,
                RankedMatches:          rankedMatches.AsReadOnly(),
                Alternatives:           alternatives,
                Summary:                strategyResult.OverallSummary,
                Unit:                   resourceType.Unit);
        }, ct);
    }

    // ================================================================
    //  2. Human-in-the-Loop (HITL) Approval
    // ================================================================

    /// <summary>
    /// Applies an authorized HITL decision to a pending <c>ResourceMatch</c> recommendation.
    /// Claims the recommendation atomically inside the transaction, prevents duplicate decisions,
    /// caps allocations to remaining request demand, reserves stock via
    /// <see cref="IInventoryService.ReserveStockInTransactionAsync"/>, computes live post-reservation
    /// alternatives for unmet demand, and clears failed tracked entities before bounded retries.
    /// </summary>
    public async Task<AllocationApprovalResultDto> DecideRecommendationAsync(
        Guid recommendationId,
        ApproveAllocationRecommendationRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (recommendationId == Guid.Empty)
            throw new AppException(422, "A valid RecommendationId is required.");

        if (!Enum.IsDefined(request.Decision))
            throw new AppException(400, $"Invalid decision action '{request.Decision}'.");

        if (request.Decision == DecisionType.Modify &&
            (request.SelectedSegments is null || request.SelectedSegments.Count == 0))
        {
            throw new AppException(422, "Modify decision requires at least one item in SelectedSegments.");
        }

        for (int attempt = 1; attempt <= DefaultMaxRetries; attempt++)
        {
            try
            {
                return await _uow.ExecuteInTransactionAsync(
                    innerCt => ExecuteHitlDecisionTransactionAsync(recommendationId, request, actor, innerCt),
                    ct);
            }
            catch (AppException ex) when (IsConcurrencyConflict(ex))
            {
                if (attempt < DefaultMaxRetries)
                {
                    await _contextRepo.ResetTrackingAsync(ct);
                    await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), ct);
                    continue;
                }

                throw new AppException(409,
                    $"Could not complete HITL decision for recommendation '{recommendationId}' " +
                    $"after {DefaultMaxRetries} attempt(s) due to concurrent modification. Please retry.");
            }
        }

        throw new AppException(409,
            $"Could not complete HITL decision for recommendation '{recommendationId}' due to concurrent modification.");
    }

    private async Task<AllocationApprovalResultDto> ExecuteHitlDecisionTransactionAsync(
        Guid recommendationId,
        ApproveAllocationRecommendationRequest request,
        User actor,
        CancellationToken innerCt)
    {
        var recommendation = await _aiRepo.GetByIdAsync(recommendationId, innerCt)
            ?? throw new AppException(404, $"AI recommendation '{recommendationId}' was not found.");

        if (recommendation.Type != AiRecommendationType.ResourceMatch)
            throw new AppException(422, $"Recommendation '{recommendationId}' is not of type ResourceMatch.");

        if (recommendation.Status != RecommendationStatus.Pending)
            throw new AppException(409, $"AI recommendation has already been decided ({recommendation.Status}).");

        if (await _decisionRepo.GetByRecommendationIdAsync(recommendation.Id, innerCt) is not null)
            throw new AppException(409, $"A HumanDecision already exists for AI recommendation '{recommendation.Id}'.");

        Guid requestId = recommendation.RequestId ?? recommendation.TargetEntityId;
        var assistanceRequest = await _requestRepo.GetByIdAsync(requestId, innerCt)
            ?? throw new AppException(404, $"Assistance request '{requestId}' was not found.");

        EnsureCriticalAuthorizationIfNeeded(assistanceRequest, actor);

        var snapshot = DeserializeProposalSnapshot(recommendation.OutputJson)
            ?? throw new AppException(422,
                $"AI recommendation '{recommendation.Id}' is missing valid stored proposal metadata (ResourceTypeId / RequestedQuantity).");

        if (snapshot.RequestedQuantity <= 0m)
            throw new AppException(422, "Stored proposal snapshot has invalid RequestedQuantity.");

        var now = DateTime.UtcNow;

        // Handle Reject / Defer cleanly without reserving stock or creating allocations
        if (request.Decision is DecisionType.Reject or DecisionType.Defer)
        {
            var rejectTarget = request.Decision == DecisionType.Reject
                ? RecommendationStatus.Rejected
                : RecommendationStatus.Deferred;

            bool claimedReject = await _contextRepo.TryClaimPendingRecommendationAsync(
                recommendation.Id, rejectTarget, innerCt);
            if (!claimedReject)
                throw new AppException(409, "AI recommendation was concurrently decided by another actor.");

            recommendation.Status = rejectTarget;

            var decision = new HumanDecision
            {
                AiRecommendationId = recommendation.Id,
                Decision           = request.Decision,
                DecidedByUserId    = actor.Id,
                DecidedByRole      = actor.Role.ToString(),
                FinalValue         = request.Decision.ToString(),
                Reason             = request.Reason,
                DecidedAtUtc       = now,
            };
            await _decisionRepo.AddAsync(decision, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                $"ALLOCATION_REC_{request.Decision.ToString().ToUpperInvariant()}",
                "AiRecommendation", recommendation.Id.ToString(),
                $"{request.Decision} resource allocation recommendation for {assistanceRequest.ReferenceNumber}. Reason: {request.Reason ?? "none"}.",
                originalValue: RecommendationStatus.Pending.ToString(),
                newValue: recommendation.Status.ToString(),
                isAiRelated: true,
                ct: innerCt);

            await _outbox.EnqueueAsync(
                AllocationEventTypes.AiDecisionMade,
                new
                {
                    requestId        = assistanceRequest.Id,
                    recommendationId = recommendation.Id,
                    action           = request.Decision.ToString().ToLowerInvariant(),
                    userName         = actor.FullName,
                    timestamp        = now,
                },
                $"ai-dec:{recommendation.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new AllocationApprovalResultDto(
                RecommendationId:          recommendation.Id,
                HumanDecisionId:           decision.Id,
                RecommendationStatus:      recommendation.Status,
                RequestId:                 assistanceRequest.Id,
                RequestedQuantity:         snapshot.RequestedQuantity,
                TotalAllocatedQuantity:    0m,
                RemainingShortageQuantity: snapshot.RequestedQuantity,
                IsPartial:                 false,
                Allocations:               Array.Empty<ResourceAllocationDto>(),
                RemainingAlternatives:     snapshot.Alternatives,
                Summary:                   $"Recommendation {recommendation.Status.ToString().ToLowerInvariant()} by {actor.FullName}. No stock reserved.");
        }

        // --- Approve / Modify flow ---
        // Serialize concurrent allocations against this AssistanceRequest row before reading cumulative demand
        await _contextRepo.LockRequestForAllocationAsync(assistanceRequest.Id, innerCt);
        assistanceRequest = await _requestRepo.GetByIdAsync(assistanceRequest.Id, innerCt) ?? assistanceRequest;

        EnsureRequestEligibleForAllocation(assistanceRequest);

        var existingAllocations = await _allocationRepo.GetByRequestIdAsync(assistanceRequest.Id, innerCt);
        if (existingAllocations.Any(a => a.AiRecommendationId == recommendation.Id))
            throw new AppException(409,
                $"Resource allocations have already been created for recommendation '{recommendation.Id}'.");

        decimal alreadyAllocated = SumActiveOrFulfilledQuantity(existingAllocations);
        decimal remainingDemand  = Math.Max(0m, snapshot.RequestedQuantity - alreadyAllocated);
        if (remainingDemand <= 0m)
            throw new AppException(409,
                $"Request '{assistanceRequest.ReferenceNumber}' has already met its requested quantity ({snapshot.RequestedQuantity:0.##}).");

        bool isModified = request.Decision == DecisionType.Modify || request.SelectedSegments is { Count: > 0 };
        var  approveTargetStatus = isModified ? RecommendationStatus.Modified : RecommendationStatus.Approved;

        // Atomic compare-and-set prevents concurrent duplicate approvals
        bool claimedApprove = await _contextRepo.TryClaimPendingRecommendationAsync(
            recommendation.Id, approveTargetStatus, innerCt);
        if (!claimedApprove)
            throw new AppException(409, "AI recommendation was concurrently decided by another actor.");

        recommendation.Status = approveTargetStatus;

        var existingActiveByItem = existingAllocations
            .Where(a => a.Status is AllocationStatus.Requested or AllocationStatus.Allocated or AllocationStatus.Dispatched)
            .Select(a => a.InventoryItemId)
            .ToHashSet();

        var rawSegments = BuildApprovalSegments(request, snapshot, remainingDemand, existingActiveByItem);
        if (rawSegments.Count == 0)
            throw new AppException(409,
                "No eligible warehouse stock candidates are available to fulfill this recommendation.");

        if (request.SelectedSegments is { Count: > 0 })
        {
            decimal selectedSum = request.SelectedSegments.Sum(s => s.Quantity);
            if (selectedSum > remainingDemand)
                throw new AppException(422,
                    $"Selected segment quantities sum ({selectedSum:0.##}) exceeds remaining request demand ({remainingDemand:0.##}).");
        }

        var seenSegmentItems = new HashSet<Guid>();
        foreach (var seg in rawSegments)
        {
            if (seg.InventoryItemId == Guid.Empty)
                throw new AppException(422, "Segment InventoryItemId cannot be empty.");
            if (seg.Quantity <= 0m)
                throw new AppException(422, "Each selected segment quantity must be greater than zero.");
            if (!seenSegmentItems.Add(seg.InventoryItemId))
                throw new AppException(409,
                    $"Duplicate inventory item '{seg.InventoryItemId}' in allocation segments.");
            if (existingActiveByItem.Contains(seg.InventoryItemId))
                throw new AppException(409,
                    $"An active allocation already exists for request '{assistanceRequest.ReferenceNumber}' from inventory item '{seg.InventoryItemId}'.");
        }

        // Revalidate fresh inventory availability inside transaction & enforce resource type consistency
        decimal remainingToAllocate = remainingDemand;
        decimal totalAllocated      = 0m;
        Guid?   existingPrimaryId   = existingAllocations.OrderBy(a => a.CreatedAtUtc).FirstOrDefault()?.Id;
        Guid?   batchPrimaryAllocId = null;
        var     createdAllocations  = new List<ResourceAllocation>();
        var     createdDtos         = new List<ResourceAllocationDto>();
        var     consumedByItem      = new Dictionary<Guid, decimal>();

        foreach (var seg in rawSegments)
        {
            if (remainingToAllocate <= 0m)
                break;

            var freshItem = await _inventoryRepo.GetByIdAsync(seg.InventoryItemId, innerCt)
                ?? throw new AppException(404, $"Inventory item '{seg.InventoryItemId}' was not found.");

            if (freshItem.ResourceTypeId != snapshot.ResourceTypeId)
                throw new AppException(422,
                    $"Inventory item '{freshItem.Id}' belongs to a different resource type than the proposal ({snapshot.ResourceTypeId}).");

            var warehouse = await _warehouseRepo.GetByIdAsync(freshItem.WarehouseId, innerCt)
                ?? throw new AppException(404, $"Warehouse '{freshItem.WarehouseId}' was not found.");

            if (!warehouse.IsActive)
                throw new AppException(409, $"Warehouse '{warehouse.Name}' is inactive and cannot be allocated from.");

            if (freshItem.QuantityAvailable <= 0m)
            {
                if (request.SelectedSegments is { Count: > 0 })
                    throw new AppException(409,
                        $"Selected inventory item '{freshItem.Id}' at '{warehouse.Name}' has no available stock.");
                continue;
            }

            decimal desired = Math.Min(seg.Quantity, remainingToAllocate);
            decimal canTake = Math.Min(freshItem.QuantityAvailable, desired);

            if (request.SelectedSegments is { Count: > 0 } && canTake < seg.Quantity && !request.AllowPartial)
            {
                throw new AppException(409,
                    $"Insufficient stock at '{warehouse.Name}'. Requested {seg.Quantity}, available {freshItem.QuantityAvailable}.");
            }

            await _inventoryService.ReserveStockInTransactionAsync(
                freshItem.Id, canTake, freshItem.RowVersion, actor.Id, innerCt);

            consumedByItem[freshItem.Id] = canTake;
            Guid? alternativeOfId = batchPrimaryAllocId ?? existingPrimaryId;

            var allocation = new ResourceAllocation
            {
                Id                        = Guid.NewGuid(),
                RequestId                 = assistanceRequest.Id,
                InventoryItemId           = freshItem.Id,
                Quantity                  = canTake,
                RecipientLabel            = request.RecipientLabel?.Trim() ?? assistanceRequest.ReferenceNumber,
                Notes                     = request.Notes?.Trim() ?? $"Approved from AI recommendation {recommendation.Id}",
                Status                    = AllocationStatus.Allocated,
                AlternativeOfAllocationId = alternativeOfId,
                AiRecommendationId        = recommendation.Id,
                PriorityScoreAtAllocation = assistanceRequest.PriorityScore,
                ApprovedByUserId          = actor.Id,
                AllocatedByUserId         = actor.Id,
                CreatedAtUtc              = now,
                ApprovedAtUtc             = now,
            };

            if (!batchPrimaryAllocId.HasValue && !existingPrimaryId.HasValue)
                batchPrimaryAllocId = allocation.Id;

            await _allocationRepo.AddAsync(allocation, innerCt);
            createdAllocations.Add(allocation);

            createdDtos.Add(await BuildAllocationDtoAsync(
                allocation, freshItem, assistanceRequest, actor.FullName, innerCt));

            totalAllocated      += canTake;
            remainingToAllocate = Math.Max(0m, remainingToAllocate - canTake);
        }

        if (createdAllocations.Count == 0 || totalAllocated <= 0m)
            throw new AppException(409,
                $"Insufficient inventory across all eligible warehouses for request '{assistanceRequest.ReferenceNumber}'.");

        if (!request.AllowPartial && totalAllocated < remainingDemand)
            throw new AppException(409,
                $"Only {totalAllocated:0.##} of {remainingDemand:0.##} remaining units are available across active warehouses, and partial allocation is disabled.");

        string finalSummaryValue = string.Join(",",
            createdAllocations.Select(a => $"{a.InventoryItemId}:{a.Quantity:0.##}"));

        var humanDecision = new HumanDecision
        {
            AiRecommendationId = recommendation.Id,
            Decision           = isModified ? DecisionType.Modify : DecisionType.Approve,
            DecidedByUserId    = actor.Id,
            DecidedByRole      = actor.Role.ToString(),
            FinalValue         = finalSummaryValue,
            Reason             = request.Reason,
            DecidedAtUtc       = now,
        };
        await _decisionRepo.AddAsync(humanDecision, innerCt);

        if (assistanceRequest.Status is RequestStatus.Approved or RequestStatus.Escalated)
        {
            var prevReqStatus = assistanceRequest.Status;
            assistanceRequest.Status       = RequestStatus.Allocated;
            assistanceRequest.UpdatedAtUtc = now;
            await _requestRepo.UpdateAsync(assistanceRequest, innerCt);

            await _historyRepo.AddAsync(new RequestHistory
            {
                RequestId       = assistanceRequest.Id,
                FromStatus      = prevReqStatus,
                ToStatus        = RequestStatus.Allocated,
                ChangedByUserId = actor.Id,
                Note            = $"Resources allocated ({totalAllocated:0.##} {snapshot.Unit} across {createdAllocations.Count} depot segment(s)) via AI recommendation {recommendation.Id}.",
                TimestampUtc    = now,
            }, innerCt);

            await _outbox.EnqueueAsync(
                AllocationEventTypes.RequestStatusChanged,
                new
                {
                    id        = assistanceRequest.Id,
                    from      = prevReqStatus.ToString().ToLowerInvariant(),
                    to        = RequestStatus.Allocated.ToString().ToLowerInvariant(),
                    changedBy = actor.FullName,
                },
                $"req-status:{assistanceRequest.Id}:{RequestStatus.Allocated}:{Guid.NewGuid():N}",
                innerCt);
        }

        await _auditService.RecordAsync(
            actor.Id, actor.FullName, actor.Role.ToString(),
            "ALLOCATION_RECOMMENDATION_APPROVED", "AiRecommendation", recommendation.Id.ToString(),
            $"Approved resource allocation for {assistanceRequest.ReferenceNumber}: {totalAllocated:0.##}/{remainingDemand:0.##} {snapshot.Unit} across {createdAllocations.Count} warehouse(s).",
            originalValue: RecommendationStatus.Pending.ToString(),
            newValue: recommendation.Status.ToString(),
            isAiRelated: true,
            ct: innerCt);

        decimal remainingShortage = Math.Max(0m, remainingDemand - totalAllocated);
        bool isPartial = remainingShortage > 0m;

        var remainingAlts = isPartial
            ? await BuildLivePostReservationAlternativesAsync(
                assistanceRequest, snapshot.ResourceTypeId, remainingShortage, consumedByItem, innerCt)
            : Array.Empty<ShortageAlternativeDto>();

        await _outbox.EnqueueAsync(
            AllocationEventTypes.AiDecisionMade,
            new
            {
                requestId        = assistanceRequest.Id,
                recommendationId = recommendation.Id,
                action           = (isModified ? DecisionType.Modify : DecisionType.Approve).ToString().ToLowerInvariant(),
                userName         = actor.FullName,
                timestamp        = now,
            },
            $"ai-dec:{recommendation.Id}:{Guid.NewGuid():N}",
            innerCt);

        foreach (var created in createdAllocations)
        {
            await _outbox.EnqueueAsync(
                AllocationEventTypes.AllocationCreated,
                new
                {
                    allocationId    = created.Id,
                    requestId       = created.RequestId,
                    inventoryItemId = created.InventoryItemId,
                    quantity        = created.Quantity,
                    status          = created.Status.ToString().ToLowerInvariant(),
                    createdAtUtc    = created.CreatedAtUtc,
                },
                $"alloc-created:{created.Id}:{Guid.NewGuid():N}",
                innerCt);
        }

        if (isPartial)
        {
            var rt = await _resourceTypeRepo.GetByIdAsync(snapshot.ResourceTypeId, innerCt);
            await EnqueueShortageDetectedEventAsync(
                snapshot.ResourceTypeId,
                rt?.Name ?? assistanceRequest.Category.ToString(),
                new[] { assistanceRequest.Id },
                remainingShortage,
                innerCt);
        }

        await _uow.SaveChangesAsync(innerCt);

        return new AllocationApprovalResultDto(
            RecommendationId:          recommendation.Id,
            HumanDecisionId:           humanDecision.Id,
            RecommendationStatus:      recommendation.Status,
            RequestId:                 assistanceRequest.Id,
            RequestedQuantity:         remainingDemand,
            TotalAllocatedQuantity:    totalAllocated,
            RemainingShortageQuantity: remainingShortage,
            IsPartial:                 isPartial,
            Allocations:               createdDtos.AsReadOnly(),
            RemainingAlternatives:     remainingAlts,
            Summary: isPartial
                ? $"Partially allocated {totalAllocated:0.##} of {remainingDemand:0.##} {snapshot.Unit} across {createdAllocations.Count} warehouse(s); {remainingShortage:0.##} {snapshot.Unit} remain short."
                : $"Fully allocated {totalAllocated:0.##} {snapshot.Unit} across {createdAllocations.Count} warehouse(s).");
    }

    // ================================================================
    //  2b. Direct Allocation Creation (POST /api/allocations)
    // ================================================================

    /// <summary>
    /// Creates a direct <see cref="ResourceAllocation"/> and reserves stock atomically
    /// with bounded retries. Enforces request eligibility, critical-action authorization,
    /// pending HITL recommendation bypass protection, canonical unit validation, duplicate
    /// active item protection, and remaining demand limits.
    /// </summary>
    public async Task<ResourceAllocationDto> CreateDirectAllocationAsync(
        CreateAllocationRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (request.ResourceId == Guid.Empty)
            throw new AppException(422, "A valid ResourceId (InventoryItemId) is required.");

        if (request.Quantity <= 0m)
            throw new AppException(422, "Allocation quantity must be greater than zero.");

        if (!request.RequestId.HasValue || request.RequestId.Value == Guid.Empty)
            throw new AppException(422,
                "A valid RequestId is required because ResourceAllocation.RequestId is a non-nullable foreign key.");

        for (int attempt = 1; attempt <= DefaultMaxRetries; attempt++)
        {
            try
            {
                return await _uow.ExecuteInTransactionAsync(async innerCt =>
                {
                    await _contextRepo.LockRequestForAllocationAsync(request.RequestId.Value, innerCt);

                    var assistanceRequest = await _requestRepo.GetByIdAsync(request.RequestId.Value, innerCt)
                        ?? throw new AppException(404, $"Assistance request '{request.RequestId.Value}' was not found.");

                    EnsureRequestEligibleForAllocation(assistanceRequest);
                    EnsureCriticalAuthorizationIfNeeded(assistanceRequest, actor);

                    if (await _contextRepo.HasPendingResourceRecommendationAsync(assistanceRequest.Id, innerCt))
                        throw new AppException(409,
                            $"A pending ResourceMatch AI recommendation exists for request '{assistanceRequest.ReferenceNumber}'. " +
                            "Complete Human-in-the-Loop review instead of creating an unlinked direct allocation.");

                    var item = await _inventoryRepo.GetByIdAsync(request.ResourceId, innerCt)
                        ?? throw new AppException(404, $"Inventory item '{request.ResourceId}' was not found.");

                    var resourceType = await _resourceTypeRepo.GetByIdAsync(item.ResourceTypeId, innerCt)
                        ?? throw new AppException(404, $"Resource type '{item.ResourceTypeId}' for inventory item '{item.Id}' was not found.");

                    ValidateResourceUnit(resourceType, request.Unit);

                    var warehouse = await _warehouseRepo.GetByIdAsync(item.WarehouseId, innerCt)
                        ?? throw new AppException(404, $"Warehouse '{item.WarehouseId}' was not found.");

                    if (!warehouse.IsActive)
                        throw new AppException(409, $"Warehouse '{warehouse.Name}' is inactive.");

                    var existingAllocations = await _allocationRepo.GetByRequestIdAsync(assistanceRequest.Id, innerCt);
                    if (existingAllocations.Any(a =>
                            a.InventoryItemId == item.Id &&
                            a.Status is AllocationStatus.Requested or AllocationStatus.Allocated or AllocationStatus.Dispatched))
                    {
                        throw new AppException(409,
                            $"An active allocation already exists for request '{assistanceRequest.ReferenceNumber}' from this inventory item.");
                    }

                    // Enforce remaining demand if a prior approved ResourceMatch proposal defines RequestedQuantity
                    await EnsureWithinApprovedRecommendationDemandAsync(
                        existingAllocations, request.Quantity, assistanceRequest.ReferenceNumber, innerCt);

                    await _inventoryService.ReserveStockInTransactionAsync(
                        item.Id, request.Quantity, item.RowVersion, actor.Id, innerCt);

                    Guid? primaryExistingId = existingAllocations.OrderBy(a => a.CreatedAtUtc).FirstOrDefault()?.Id;
                    var now = DateTime.UtcNow;

                    var allocation = new ResourceAllocation
                    {
                        Id                        = Guid.NewGuid(),
                        RequestId                 = assistanceRequest.Id,
                        InventoryItemId           = item.Id,
                        Quantity                  = request.Quantity,
                        RecipientLabel            = request.Recipient?.Trim() ?? assistanceRequest.ReferenceNumber,
                        Notes                     = request.Notes?.Trim(),
                        Status                    = AllocationStatus.Allocated,
                        AlternativeOfAllocationId = primaryExistingId,
                        PriorityScoreAtAllocation = assistanceRequest.PriorityScore,
                        AllocatedByUserId         = actor.Id,
                        ApprovedByUserId          = actor.Id,
                        CreatedAtUtc              = now,
                        ApprovedAtUtc             = now,
                    };

                    await _allocationRepo.AddAsync(allocation, innerCt);

                    if (assistanceRequest.Status is RequestStatus.Approved or RequestStatus.Escalated)
                    {
                        var prev = assistanceRequest.Status;
                        assistanceRequest.Status       = RequestStatus.Allocated;
                        assistanceRequest.UpdatedAtUtc = now;
                        await _requestRepo.UpdateAsync(assistanceRequest, innerCt);

                        await _historyRepo.AddAsync(new RequestHistory
                        {
                            RequestId       = assistanceRequest.Id,
                            FromStatus      = prev,
                            ToStatus        = RequestStatus.Allocated,
                            ChangedByUserId = actor.Id,
                            Note            = $"Direct resource allocation created ({request.Quantity:0.##} {resourceType.Unit} of {resourceType.Name} from {warehouse.Name}).",
                            TimestampUtc    = now,
                        }, innerCt);

                        await _outbox.EnqueueAsync(
                            AllocationEventTypes.RequestStatusChanged,
                            new
                            {
                                id        = assistanceRequest.Id,
                                from      = prev.ToString().ToLowerInvariant(),
                                to        = RequestStatus.Allocated.ToString().ToLowerInvariant(),
                                changedBy = actor.FullName,
                            },
                            $"req-status:{assistanceRequest.Id}:{RequestStatus.Allocated}:{Guid.NewGuid():N}",
                            innerCt);
                    }

                    await _auditService.RecordAsync(
                        actor.Id, actor.FullName, actor.Role.ToString(),
                        "ALLOCATION_CREATED", "ResourceAllocation", allocation.Id.ToString(),
                        $"Created direct allocation of {request.Quantity:0.##} {resourceType.Unit} ({resourceType.Name}) for {assistanceRequest.ReferenceNumber}.",
                        newValue: JsonSerializer.Serialize(new { allocation.InventoryItemId, allocation.Quantity, allocation.Status }, JsonOptions),
                        ct: innerCt);

                    await _outbox.EnqueueAsync(
                        AllocationEventTypes.AllocationCreated,
                        new
                        {
                            allocationId    = allocation.Id,
                            requestId       = allocation.RequestId,
                            inventoryItemId = allocation.InventoryItemId,
                            quantity        = allocation.Quantity,
                            status          = allocation.Status.ToString().ToLowerInvariant(),
                            createdAtUtc    = allocation.CreatedAtUtc,
                        },
                        $"alloc-created:{allocation.Id}:{Guid.NewGuid():N}",
                        innerCt);

                    await _uow.SaveChangesAsync(innerCt);
                    return await BuildAllocationDtoAsync(allocation, item, assistanceRequest, actor.FullName, innerCt);
                }, ct);
            }
            catch (AppException ex) when (IsConcurrencyConflict(ex))
            {
                if (attempt < DefaultMaxRetries)
                {
                    await _contextRepo.ResetTrackingAsync(ct);
                    await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), ct);
                    continue;
                }

                throw new AppException(409,
                    $"Could not create allocation for resource '{request.ResourceId}' after {DefaultMaxRetries} attempt(s) due to concurrent modification.");
            }
        }

        throw new AppException(409, $"Could not create allocation for resource '{request.ResourceId}'.");
    }

    // ================================================================
    //  3. Shortage Resolution Integration
    // ================================================================

    /// <summary>
    /// Resolves competing urgent requests for one resource type in descending priority order via
    /// <see cref="ShortageResolver"/> using actual <see cref="HouseholdProfile"/> vulnerability data.
    /// When <paramref name="commitAllocations"/> is true, enforces critical-action authorization,
    /// HITL bypass checks, remaining demand caps, and reserves each distinct <c>InventoryItemId</c>
    /// once atomically inside the transaction with bounded retry.
    /// </summary>
    public async Task<BatchShortageResolveResultDto> ResolveShortagesAsync(
        BatchShortageResolveRequest request,
        Guid actorId,
        UserRole actorRole,
        bool commitAllocations = false,
        AllocationScoringWeights? weights = null,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (request.ResourceTypeId == Guid.Empty)
            throw new AppException(422, "A valid ResourceTypeId is required.");

        if (request.CompetingRequests is null || request.CompetingRequests.Count == 0)
            throw new AppException(422, "At least one competing request is required.");

        var seenReqIds = new HashSet<Guid>();
        foreach (var comp in request.CompetingRequests)
        {
            if (comp.RequestId == Guid.Empty)
                throw new AppException(422, "Each competing request must have a valid RequestId.");
            if (comp.RequestedQuantity <= 0m)
                throw new AppException(422, $"RequestedQuantity for request '{comp.RequestId}' must be greater than zero.");
            if (!seenReqIds.Add(comp.RequestId))
                throw new AppException(409, $"Duplicate RequestId '{comp.RequestId}' in batch shortage resolution.");
        }

        var resourceType = await _resourceTypeRepo.GetByIdAsync(request.ResourceTypeId, ct)
            ?? throw new AppException(404, $"Resource type '{request.ResourceTypeId}' was not found.");

        ValidateResourceUnit(resourceType, request.Unit);

        if (!commitAllocations)
        {
            var resolution = await RunShortageResolverAsync(
                request, resourceType, weights, enforceCommitEligibility: false, actor: actor, ct);

            return ShortageResolver.MapToDto(resolution);
        }

        for (int attempt = 1; attempt <= DefaultMaxRetries; attempt++)
        {
            try
            {
                return await _uow.ExecuteInTransactionAsync(async innerCt =>
                {
                    foreach (var reqId in request.CompetingRequests
                        .Select(c => c.RequestId)
                        .Distinct()
                        .OrderBy(id => id))
                    {
                        await _contextRepo.LockRequestForAllocationAsync(reqId, innerCt);
                    }

                    var resolution = await RunShortageResolverAsync(
                        request, resourceType, weights, enforceCommitEligibility: true, actor: actor, innerCt);

                    // Aggregate batch consumption per distinct InventoryItemId so each item is reserved
                    // ONCE inside the transaction (prevents stale RowVersion on intra-tx double reserve).
                    var batchReserveTotals = new Dictionary<Guid, decimal>();
                    foreach (var outcome in resolution.Outcomes)
                    {
                        foreach (var seg in outcome.AllocationSegments)
                        {
                            batchReserveTotals[seg.InventoryItemId] =
                                batchReserveTotals.GetValueOrDefault(seg.InventoryItemId) + seg.QuantityConsumed;
                        }
                    }

                    foreach (var (itemId, totalBatchQty) in batchReserveTotals)
                    {
                        var freshItem = await _inventoryRepo.GetByIdAsync(itemId, innerCt)
                            ?? throw new AppException(404, $"Inventory item '{itemId}' was not found.");

                        await _inventoryService.ReserveStockInTransactionAsync(
                            freshItem.Id, totalBatchQty, freshItem.RowVersion, actor.Id, innerCt);
                    }

                    var resolvedDtos       = new List<ResolvedRequestAllocationDto>();
                    var createdAllocations = new List<ResourceAllocation>();
                    var now                = DateTime.UtcNow;

                    foreach (var outcome in resolution.Outcomes)
                    {
                        if (outcome.AllocationSegments.Count == 0)
                        {
                            resolvedDtos.Add(new ResolvedRequestAllocationDto(
                                RequestId:                 outcome.RequestId,
                                AllocatedQuantity:         0m,
                                UnmetQuantity:             outcome.UnmetQuantity,
                                IsPartial:                 false,
                                InventoryItemId:           null,
                                AllocationId:              null,
                                AlternativeOfAllocationId: null,
                                ProposedAlternatives:      outcome.ProposedAlternatives));
                            continue;
                        }

                        var assistanceRequest = await _requestRepo.GetByIdAsync(outcome.RequestId, innerCt)
                            ?? throw new AppException(404, $"Assistance request '{outcome.RequestId}' was not found.");

                        var existingAllocations = await _allocationRepo.GetByRequestIdAsync(assistanceRequest.Id, innerCt);
                        Guid? existingPrimaryId = existingAllocations.OrderBy(a => a.CreatedAtUtc).FirstOrDefault()?.Id;
                        Guid? batchPrimaryId    = null;

                        for (int idx = 0; idx < outcome.AllocationSegments.Count; idx++)
                        {
                            var seg     = outcome.AllocationSegments[idx];
                            Guid? altOf = batchPrimaryId ?? existingPrimaryId;

                            var allocation = new ResourceAllocation
                            {
                                Id                        = Guid.NewGuid(),
                                RequestId                 = assistanceRequest.Id,
                                InventoryItemId           = seg.InventoryItemId,
                                Quantity                  = seg.QuantityConsumed,
                                RecipientLabel            = assistanceRequest.ReferenceNumber,
                                Notes                     = $"Batch shortage resolution for {resourceType.Name}",
                                Status                    = AllocationStatus.Allocated,
                                AlternativeOfAllocationId = altOf,
                                PriorityScoreAtAllocation = assistanceRequest.PriorityScore,
                                ApprovedByUserId          = actor.Id,
                                AllocatedByUserId         = actor.Id,
                                CreatedAtUtc              = now,
                                ApprovedAtUtc             = now,
                            };

                            if (!batchPrimaryId.HasValue && !existingPrimaryId.HasValue)
                                batchPrimaryId = allocation.Id;

                            await _allocationRepo.AddAsync(allocation, innerCt);
                            createdAllocations.Add(allocation);

                            resolvedDtos.Add(new ResolvedRequestAllocationDto(
                                RequestId:                 outcome.RequestId,
                                AllocatedQuantity:         seg.QuantityConsumed,
                                UnmetQuantity:             idx == 0 ? outcome.UnmetQuantity : 0m,
                                IsPartial:                 outcome.IsPartial,
                                InventoryItemId:           seg.InventoryItemId,
                                AllocationId:              allocation.Id,
                                AlternativeOfAllocationId: altOf,
                                ProposedAlternatives:      idx == 0 ? outcome.ProposedAlternatives : Array.Empty<ShortageAlternativeDto>()));
                        }

                        if (assistanceRequest.Status is RequestStatus.Approved or RequestStatus.Escalated)
                        {
                            var prev = assistanceRequest.Status;
                            assistanceRequest.Status       = RequestStatus.Allocated;
                            assistanceRequest.UpdatedAtUtc = now;
                            await _requestRepo.UpdateAsync(assistanceRequest, innerCt);

                            await _historyRepo.AddAsync(new RequestHistory
                            {
                                RequestId       = assistanceRequest.Id,
                                FromStatus      = prev,
                                ToStatus        = RequestStatus.Allocated,
                                ChangedByUserId = actor.Id,
                                Note            = $"Batch shortage resolution allocated {outcome.AllocatedQuantity:0.##} {resourceType.Unit} of {resourceType.Name}.",
                                TimestampUtc    = now,
                            }, innerCt);

                            await _outbox.EnqueueAsync(
                                AllocationEventTypes.RequestStatusChanged,
                                new
                                {
                                    id        = assistanceRequest.Id,
                                    from      = prev.ToString().ToLowerInvariant(),
                                    to        = RequestStatus.Allocated.ToString().ToLowerInvariant(),
                                    changedBy = actor.FullName,
                                },
                                $"req-status:{assistanceRequest.Id}:{RequestStatus.Allocated}:{Guid.NewGuid():N}",
                                innerCt);
                        }
                    }

                    await _auditService.RecordAsync(
                        actor.Id, actor.FullName, actor.Role.ToString(),
                        "BATCH_SHORTAGE_RESOLVED", "ResourceType", resourceType.Id.ToString(),
                        $"Committed batch shortage resolution for '{resourceType.Name}': allocated {resolution.TotalAllocated:0.##}/{resolution.TotalDemandRequested:0.##} {resourceType.Unit} across {resolution.TotalRequestsProcessed} request(s).",
                        ct: innerCt);

                    foreach (var created in createdAllocations)
                    {
                        await _outbox.EnqueueAsync(
                            AllocationEventTypes.AllocationCreated,
                            new
                            {
                                allocationId    = created.Id,
                                requestId       = created.RequestId,
                                inventoryItemId = created.InventoryItemId,
                                quantity        = created.Quantity,
                                status          = created.Status.ToString().ToLowerInvariant(),
                                createdAtUtc    = created.CreatedAtUtc,
                            },
                            $"alloc-created:{created.Id}:{Guid.NewGuid():N}",
                            innerCt);
                    }

                    if (resolution.TotalShortage > 0m)
                    {
                        var shortReqIds = resolution.Outcomes
                            .Where(o => o.UnmetQuantity > 0m)
                            .Select(o => o.RequestId)
                            .ToList();

                        await EnqueueShortageDetectedEventAsync(
                            resourceType.Id, resourceType.Name, shortReqIds, resolution.TotalShortage, innerCt);
                    }

                    await _uow.SaveChangesAsync(innerCt);

                    return new BatchShortageResolveResultDto(
                        ResourceTypeId:         resolution.ResourceTypeId,
                        ResourceTypeName:       resolution.ResourceTypeName,
                        TotalAvailableStock:    resolution.TotalAvailableStock,
                        TotalDemandRequested:   resolution.TotalDemandRequested,
                        TotalAllocated:         resolution.TotalAllocated,
                        TotalShortage:          resolution.TotalShortage,
                        TotalRequestsProcessed: resolution.TotalRequestsProcessed,
                        Allocations:            resolvedDtos.AsReadOnly());
                }, ct);
            }
            catch (AppException ex) when (IsConcurrencyConflict(ex))
            {
                if (attempt < DefaultMaxRetries)
                {
                    await _contextRepo.ResetTrackingAsync(ct);
                    await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), ct);
                    continue;
                }

                throw new AppException(409,
                    $"Could not commit batch shortage resolution for '{resourceType.Name}' after {DefaultMaxRetries} attempt(s) due to concurrent modification.");
            }
        }

        throw new AppException(409, $"Could not commit batch shortage resolution for '{resourceType.Name}'.");
    }

    // ================================================================
    //  4. Allocation Management (List, GetById, Single-Owner Lifecycle)
    // ================================================================

    /// <summary>
    /// Returns a paginated, filtered, searched (applied before pagination), and sorted list of allocations.
    /// </summary>
    public async Task<PagedResult<ResourceAllocationDto>> ListAsync(
        AllocationFilterParams filters,
        CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(filters.Page, filters.PageSize);

        var (items, total) = await _allocationRepo.ListAsync(
            requestId:       filters.RequestId,
            inventoryItemId: filters.ResourceId,
            warehouseId:     filters.WarehouseId,
            status:          filters.Status,
            search:          filters.Search?.Trim(),
            page:            page,
            pageSize:        pageSize,
            sortBy:          filters.SortBy,
            sortDescending:  filters.SortDescending,
            ct:              ct);

        var dtos = new List<ResourceAllocationDto>(items.Count);
        foreach (var allocation in items)
        {
            dtos.Add(await MapAllocationToDtoAsync(allocation, ct));
        }

        return new PagedResult<ResourceAllocationDto>(dtos.AsReadOnly(), total, page, pageSize);
    }

    /// <summary>Returns a single resource allocation by identifier. Throws 404 when not found.</summary>
    public async Task<ResourceAllocationDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var allocation = await _allocationRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, $"Resource allocation '{id}' was not found.");

        return await MapAllocationToDtoAsync(allocation, ct);
    }

    /// <summary>
    /// Validates and executes allocation status transitions with bounded concurrency retry
    /// and fresh tracking state on each attempt. Delegates core transition logic to
    /// <see cref="TransitionStatusInTransactionAsync"/>.
    /// </summary>
    public async Task<ResourceAllocationDto> UpdateStatusAsync(
        Guid id,
        UpdateAllocationStatusRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        _ = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (!Enum.TryParse<AllocationStatus>(request.Status?.Trim(), ignoreCase: true, out var targetStatus) ||
            !Enum.IsDefined(targetStatus))
        {
            throw new AppException(400, $"Invalid allocation status: '{request.Status}'.");
        }

        if (targetStatus is AllocationStatus.Dispatched or AllocationStatus.Delivered)
        {
            throw new AppException(409,
                $"Allocations cannot transition directly to '{targetStatus}' via the allocation status endpoint. " +
                "Schedule and advance a dispatch via POST /api/dispatches and PUT /api/dispatches/{id}/status so dispatch tracking and stock consumption remain synchronized.");
        }

        for (int attempt = 1; attempt <= DefaultMaxRetries; attempt++)
        {
            try
            {
                return await _uow.ExecuteInTransactionAsync(async innerCt =>
                {
                    var dto = await TransitionStatusInTransactionAsync(
                        id, targetStatus, request.Notes, actorId, innerCt);
                    await _uow.SaveChangesAsync(innerCt);
                    return dto;
                }, ct);
            }
            catch (AppException ex) when (IsConcurrencyConflict(ex))
            {
                if (attempt < DefaultMaxRetries)
                {
                    await _contextRepo.ResetTrackingAsync(ct);
                    await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), ct);
                    continue;
                }

                throw new AppException(409,
                    $"Could not update allocation '{id}' status to '{targetStatus}' after {DefaultMaxRetries} attempt(s) due to concurrent modification.");
            }
        }

        throw new AppException(409, $"Could not update allocation '{id}' status.");
    }

    /// <summary>
    /// Single-owner transaction-participating transition entrypoint for <c>AllocationService</c>
    /// and Phase 3.6 <c>DispatchService</c>. Performs stock reservation (<c>Requested -&gt; Allocated</c>)
    /// and consumption (<c>Dispatched -&gt; Delivered</c>) once inside the caller's active transaction.
    /// </summary>
    public async Task<ResourceAllocationDto> TransitionStatusInTransactionAsync(
        Guid allocationId,
        AllocationStatus targetStatus,
        string? notes,
        Guid actorId,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        var allocation = await _allocationRepo.GetByIdAsync(allocationId, ct)
            ?? throw new AppException(404, $"Resource allocation '{allocationId}' was not found.");

        ValidateAllocationStatusTransition(allocation.Status, targetStatus);

        if (targetStatus is AllocationStatus.Allocated or AllocationStatus.Delivered)
            await _contextRepo.LockRequestForAllocationAsync(allocation.RequestId, ct);

        var assistanceRequest = await _requestRepo.GetByIdAsync(allocation.RequestId, ct)
            ?? throw new AppException(404, $"Assistance request '{allocation.RequestId}' for allocation '{allocation.Id}' was not found.");

        EnsureCriticalAuthorizationIfNeeded(assistanceRequest, actor);

        var item = await _inventoryRepo.GetByIdAsync(allocation.InventoryItemId, ct)
            ?? throw new AppException(404, $"Inventory item '{allocation.InventoryItemId}' was not found.");

        var prevStatus = allocation.Status;
        var now        = DateTime.UtcNow;

        if (prevStatus == AllocationStatus.Requested && targetStatus == AllocationStatus.Allocated)
        {
            EnsureRequestEligibleForAllocation(assistanceRequest);

            if (allocation.AiRecommendationId.HasValue)
            {
                var linkedRec = await _aiRepo.GetByIdAsync(allocation.AiRecommendationId.Value, ct)
                    ?? throw new AppException(404, $"Linked AI recommendation '{allocation.AiRecommendationId.Value}' was not found.");

                if (linkedRec.Status is not (RecommendationStatus.Approved or RecommendationStatus.Modified))
                    throw new AppException(409,
                        $"Linked AI recommendation '{linkedRec.Id}' is in status '{linkedRec.Status}' and has not been HITL-approved.");
            }
            else if (await _contextRepo.HasPendingResourceRecommendationAsync(assistanceRequest.Id, ct))
            {
                throw new AppException(409,
                    $"A pending ResourceMatch AI recommendation exists for request '{assistanceRequest.ReferenceNumber}'. Complete HITL review first.");
            }

            var existingAllocations = await _allocationRepo.GetByRequestIdAsync(assistanceRequest.Id, ct);
            await EnsureWithinApprovedRecommendationDemandAsync(
                existingAllocations, allocation.Quantity, assistanceRequest.ReferenceNumber, ct);

            await _inventoryService.ReserveStockInTransactionAsync(
                item.Id, allocation.Quantity, item.RowVersion, actor.Id, ct);

            allocation.ApprovedByUserId ??= actor.Id;
            allocation.ApprovedAtUtc    ??= now;
        }
        else if (prevStatus == AllocationStatus.Dispatched && targetStatus == AllocationStatus.Delivered)
        {
            await _inventoryService.ConsumeStockInTransactionAsync(
                item.Id, allocation.Quantity, item.RowVersion, actor.Id, ct);
        }

        allocation.Status = targetStatus;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            allocation.Notes = string.IsNullOrWhiteSpace(allocation.Notes)
                ? notes.Trim()
                : $"{allocation.Notes} | {notes.Trim()}";
        }

        await _allocationRepo.UpdateAsync(allocation, ct);

        await SyncRequestStatusFromAllocationTransitionAsync(
            assistanceRequest, allocation.Id, targetStatus, actor, now, ct);

        await _auditService.RecordAsync(
            actor.Id, actor.FullName, actor.Role.ToString(),
            "ALLOCATION_STATUS_CHANGED", "ResourceAllocation", allocation.Id.ToString(),
            $"Allocation status transitioned from {prevStatus} to {targetStatus}. Note: {notes ?? "none"}.",
            originalValue: prevStatus.ToString(),
            newValue: targetStatus.ToString(),
            ct: ct);

        await _outbox.EnqueueAsync(
            AllocationEventTypes.AllocationStatusChanged,
            new
            {
                allocationId = allocation.Id,
                requestId    = allocation.RequestId,
                fromStatus   = prevStatus.ToString().ToLowerInvariant(),
                toStatus     = targetStatus.ToString().ToLowerInvariant(),
                updatedAtUtc = now,
            },
            $"alloc-status:{allocation.Id}:{targetStatus}:{Guid.NewGuid():N}",
            ct);

        return await BuildAllocationDtoAsync(allocation, item, assistanceRequest, actor.FullName, ct);
    }

    /// <summary>
    /// Single-owner transaction-participating reservation release method for Phase 3.6 dispatch failures
    /// or aborted allocations. Guarded against double-release: fails with 409 if not currently reserved
    /// (<c>Allocated</c> or <c>Dispatched</c>), releases reserved stock once, and resets status to <c>Requested</c>.
    /// </summary>
    public async Task<ResourceAllocationDto> ReleaseAllocationStockInTransactionAsync(
        Guid allocationId,
        string? reason,
        Guid actorId,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        var allocation = await _allocationRepo.GetByIdAsync(allocationId, ct)
            ?? throw new AppException(404, $"Resource allocation '{allocationId}' was not found.");

        if (allocation.Status is not (AllocationStatus.Allocated or AllocationStatus.Dispatched))
            throw new AppException(409,
                $"Cannot release reservation for allocation '{allocationId}' in status '{allocation.Status}' " +
                "(either already released or already delivered).");

        var assistanceRequest = await _requestRepo.GetByIdAsync(allocation.RequestId, ct)
            ?? throw new AppException(404, $"Assistance request '{allocation.RequestId}' was not found.");

        EnsureCriticalAuthorizationIfNeeded(assistanceRequest, actor);

        var item = await _inventoryRepo.GetByIdAsync(allocation.InventoryItemId, ct)
            ?? throw new AppException(404, $"Inventory item '{allocation.InventoryItemId}' was not found.");

        var prevStatus = allocation.Status;

        await _inventoryService.ReleaseStockInTransactionAsync(
            item.Id, allocation.Quantity, item.RowVersion, actor.Id, ct);

        allocation.Status = AllocationStatus.Requested;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            allocation.Notes = string.IsNullOrWhiteSpace(allocation.Notes)
                ? $"Reservation released: {reason.Trim()}"
                : $"{allocation.Notes} | Reservation released: {reason.Trim()}";
        }

        await _allocationRepo.UpdateAsync(allocation, ct);

        var now = DateTime.UtcNow;
        var siblings = await _allocationRepo.GetByRequestIdAsync(assistanceRequest.Id, ct);
        bool anyRemainingActive = siblings.Any(a =>
            a.Id != allocation.Id &&
            a.Status is AllocationStatus.Allocated or AllocationStatus.Dispatched);
        bool anyRemainingInTransit = siblings.Any(a =>
            a.Id != allocation.Id &&
            a.Status == AllocationStatus.Dispatched);

        if (!anyRemainingActive &&
            assistanceRequest.Status is RequestStatus.Allocated or RequestStatus.Dispatched)
        {
            var prevReqStatus = assistanceRequest.Status;
            assistanceRequest.Status       = RequestStatus.Escalated;
            assistanceRequest.UpdatedAtUtc = now;
            await _requestRepo.UpdateAsync(assistanceRequest, ct);

            await _historyRepo.AddAsync(new RequestHistory
            {
                RequestId       = assistanceRequest.Id,
                FromStatus      = prevReqStatus,
                ToStatus        = RequestStatus.Escalated,
                ChangedByUserId = actor.Id,
                Note            = $"Allocation '{allocation.Id}' reservation released ({allocation.Quantity:0.##} units); escalated for re-allocation. Reason: {reason ?? "unspecified"}.",
                TimestampUtc    = now,
            }, ct);

            await _outbox.EnqueueAsync(
                AllocationEventTypes.RequestStatusChanged,
                new
                {
                    id        = assistanceRequest.Id,
                    from      = prevReqStatus.ToString().ToLowerInvariant(),
                    to        = RequestStatus.Escalated.ToString().ToLowerInvariant(),
                    changedBy = actor.FullName,
                },
                $"req-status:{assistanceRequest.Id}:{RequestStatus.Escalated}:{Guid.NewGuid():N}",
                ct);
        }
        else if (!anyRemainingInTransit && assistanceRequest.Status == RequestStatus.Dispatched)
        {
            var prevReqStatus = assistanceRequest.Status;
            assistanceRequest.Status       = RequestStatus.Allocated;
            assistanceRequest.UpdatedAtUtc = now;
            await _requestRepo.UpdateAsync(assistanceRequest, ct);

            await _historyRepo.AddAsync(new RequestHistory
            {
                RequestId       = assistanceRequest.Id,
                FromStatus      = prevReqStatus,
                ToStatus        = RequestStatus.Allocated,
                ChangedByUserId = actor.Id,
                Note            = $"Dispatched allocation '{allocation.Id}' reservation released ({allocation.Quantity:0.##} units); request reverted to Allocated while other segment(s) remain reserved. Reason: {reason ?? "unspecified"}.",
                TimestampUtc    = now,
            }, ct);

            await _outbox.EnqueueAsync(
                AllocationEventTypes.RequestStatusChanged,
                new
                {
                    id        = assistanceRequest.Id,
                    from      = prevReqStatus.ToString().ToLowerInvariant(),
                    to        = RequestStatus.Allocated.ToString().ToLowerInvariant(),
                    changedBy = actor.FullName,
                },
                $"req-status:{assistanceRequest.Id}:{RequestStatus.Allocated}:{Guid.NewGuid():N}",
                ct);
        }
        else
        {
            await _historyRepo.AddAsync(new RequestHistory
            {
                RequestId       = assistanceRequest.Id,
                FromStatus      = assistanceRequest.Status,
                ToStatus        = assistanceRequest.Status,
                ChangedByUserId = actor.Id,
                Note            = $"Partial allocation '{allocation.Id}' ({allocation.Quantity:0.##} units) released back to Requested while other segments remain active. Reason: {reason ?? "unspecified"}.",
                TimestampUtc    = now,
            }, ct);
        }

        await _auditService.RecordAsync(
            actor.Id, actor.FullName, actor.Role.ToString(),
            "ALLOCATION_RESERVATION_RELEASED", "ResourceAllocation", allocation.Id.ToString(),
            $"Released {allocation.Quantity:0.##} reserved units back to inventory. Reason: {reason ?? "unspecified"}.",
            originalValue: prevStatus.ToString(),
            newValue: AllocationStatus.Requested.ToString(),
            ct: ct);

        await _outbox.EnqueueAsync(
            AllocationEventTypes.AllocationStatusChanged,
            new
            {
                allocationId = allocation.Id,
                requestId    = allocation.RequestId,
                fromStatus   = prevStatus.ToString().ToLowerInvariant(),
                toStatus     = AllocationStatus.Requested.ToString().ToLowerInvariant(),
                reason       = reason ?? "unspecified",
                updatedAtUtc = now,
            },
            $"alloc-release:{allocation.Id}:{Guid.NewGuid():N}",
            ct);

        return await BuildAllocationDtoAsync(allocation, item, assistanceRequest, actor.FullName, ct);
    }

    // ================================================================
    //  Private Helpers
    // ================================================================

    private async Task<ShortageResolutionResult> RunShortageResolverAsync(
        BatchShortageResolveRequest request,
        ResourceType resourceType,
        AllocationScoringWeights? weights,
        bool enforceCommitEligibility,
        User actor,
        CancellationToken ct)
    {
        var activeWarehouses = await _warehouseRepo.GetActiveDepotsAsync(null, ct);
        var warehouseById    = activeWarehouses.Where(w => w.IsActive).ToDictionary(w => w.Id);

        var stockItems       = await _inventoryRepo.GetAvailableStockByResourceTypeAsync(resourceType.Id, null, ct);
        var activeAllocCache = new Dictionary<Guid, int>();

        foreach (var item in stockItems)
        {
            if (warehouseById.ContainsKey(item.WarehouseId) && !activeAllocCache.ContainsKey(item.WarehouseId))
            {
                activeAllocCache[item.WarehouseId] = await _allocationRepo.GetActiveAllocationsCountAsync(item.WarehouseId, ct);
            }
        }

        var resolverRequests = new List<ShortageResolverRequest>(request.CompetingRequests.Count);
        var householdCache   = new Dictionary<Guid, HouseholdProfile?>();
        var routeCache       = new Dictionary<(Guid ReqId, Guid WhId), (decimal DistanceKm, int Minutes)>();

        foreach (var comp in request.CompetingRequests)
        {
            var assistanceRequest = await _requestRepo.GetByIdAsync(comp.RequestId, ct)
                ?? throw new AppException(404, $"Competing assistance request '{comp.RequestId}' was not found.");

            var existingAllocations  = await _allocationRepo.GetByRequestIdAsync(assistanceRequest.Id, ct);
            decimal alreadyAllocated = SumActiveOrFulfilledQuantity(existingAllocations);
            decimal remainingDemand  = Math.Max(0m, comp.RequestedQuantity - alreadyAllocated);

            if (enforceCommitEligibility)
            {
                EnsureRequestEligibleForAllocation(assistanceRequest);
                EnsureCriticalAuthorizationIfNeeded(assistanceRequest, actor);

                if (await _contextRepo.HasPendingResourceRecommendationAsync(assistanceRequest.Id, ct))
                    throw new AppException(409,
                        $"A pending ResourceMatch AI recommendation exists for request '{assistanceRequest.ReferenceNumber}'. " +
                        "Complete Human-in-the-Loop review instead of committing batch allocations directly.");

                if (remainingDemand <= 0m)
                    throw new AppException(409,
                        $"Competing request '{assistanceRequest.ReferenceNumber}' has already met its requested quantity ({comp.RequestedQuantity:0.##}).");
            }

            if (remainingDemand <= 0m)
                continue;

            HouseholdProfile? household = null;
            if (assistanceRequest.HouseholdProfileId.HasValue)
            {
                var hhId = assistanceRequest.HouseholdProfileId.Value;
                if (!householdCache.TryGetValue(hhId, out household))
                {
                    household = await _contextRepo.GetHouseholdProfileByIdAsync(hhId, ct);
                    householdCache[hhId] = household;
                }
            }

            // Exclude inventory items already actively allocated to this specific request on commit
            var existingActiveItemsForReq = enforceCommitEligibility
                ? existingAllocations
                    .Where(a => a.Status is AllocationStatus.Requested or AllocationStatus.Allocated or AllocationStatus.Dispatched)
                    .Select(a => a.InventoryItemId)
                    .ToHashSet()
                : new HashSet<Guid>();

            var perReqCandidates = new List<WarehouseCandidateStock>();
            foreach (var item in stockItems)
            {
                if (!warehouseById.TryGetValue(item.WarehouseId, out var wh))
                    continue;

                if (item.QuantityAvailable <= 0m)
                    continue;

                if (existingActiveItemsForReq.Contains(item.Id))
                    continue;

                if (!routeCache.TryGetValue((assistanceRequest.Id, wh.Id), out var routeMetrics))
                {
                    var singleCache = new Dictionary<Guid, (decimal, int)>();
                    routeMetrics = await ComputeRouteMetricsAsync(assistanceRequest, wh, singleCache, ct);
                    routeCache[(assistanceRequest.Id, wh.Id)] = routeMetrics;
                }

                perReqCandidates.Add(new WarehouseCandidateStock(
                    Warehouse:                wh,
                    InventoryItem:            item,
                    ResourceType:             resourceType,
                    DistanceKm:               routeMetrics.DistanceKm,
                    EstimatedDeliveryMinutes: routeMetrics.Minutes,
                    ActiveAllocationsCount:   activeAllocCache[wh.Id]));
            }

            decimal effectiveScore = comp.PriorityScore > 0m
                ? comp.PriorityScore
                : EffectivePriorityScore(assistanceRequest);

            resolverRequests.Add(new ShortageResolverRequest
            {
                RequestId         = assistanceRequest.Id,
                RequestedQuantity = remainingDemand,
                PriorityScore     = effectiveScore,
                ReferenceLabel    = string.IsNullOrWhiteSpace(assistanceRequest.ReferenceNumber)
                    ? assistanceRequest.Id.ToString()
                    : assistanceRequest.ReferenceNumber,
                CandidateDepots   = perReqCandidates.AsReadOnly(),
                AssistanceRequest = assistanceRequest,
                HouseholdProfile  = household,
                ScoringWeights    = weights ?? _defaultWeights,
            });
        }

        return _shortageResolver.Resolve(resourceType.Id, resourceType.Name, resolverRequests.AsReadOnly());
    }

    private async Task<IReadOnlyList<ShortageAlternativeDto>> BuildLivePostReservationAlternativesAsync(
        AssistanceRequest assistanceRequest,
        Guid resourceTypeId,
        decimal unmetQuantity,
        Dictionary<Guid, decimal> consumedInCurrentTx,
        CancellationToken ct)
    {
        var resourceType = await _resourceTypeRepo.GetByIdAsync(resourceTypeId, ct);
        if (resourceType is null)
        {
            return new[]
            {
                new ShortageAlternativeDto(
                    AlternativeType:            "PartnerRequest",
                    Description:                $"Raise an inter-agency partner resource request for {unmetQuantity:0.##} units.",
                    AlternativeInventoryItemId: null,
                    AlternativeWarehouseId:     null,
                    PartnerOrganisationId:      null,
                    AvailableQuantity:          0m,
                    Tradeoffs:                  new[] { "Internal resource type could not be resolved for warehouse alternatives." })
            };
        }

        Guid? crisisScope = assistanceRequest.CrisisEventId == Guid.Empty ? null : assistanceRequest.CrisisEventId;
        var activeWarehouses = await _warehouseRepo.GetActiveDepotsAsync(crisisScope, ct);
        var warehouseById    = activeWarehouses.Where(w => w.IsActive).ToDictionary(w => w.Id);
        var stockItems       = await _inventoryRepo.GetAvailableStockByResourceTypeAsync(resourceTypeId, crisisScope, ct);

        var remainingCandidates = new List<WarehouseCandidateStock>();
        var routeCache          = new Dictionary<Guid, (decimal DistanceKm, int Minutes)>();

        foreach (var item in stockItems)
        {
            if (consumedInCurrentTx.ContainsKey(item.Id))
                continue; // exclude stock just allocated in this transaction

            if (!warehouseById.TryGetValue(item.WarehouseId, out var wh))
                continue;

            if (item.QuantityAvailable <= 0m)
                continue;

            var (distKm, mins) = await ComputeRouteMetricsAsync(assistanceRequest, wh, routeCache, ct);
            int activeCount = await _allocationRepo.GetActiveAllocationsCountAsync(wh.Id, ct);

            remainingCandidates.Add(new WarehouseCandidateStock(wh, item, resourceType, distKm, mins, activeCount));
        }

        HouseholdProfile? hh = assistanceRequest.HouseholdProfileId.HasValue
            ? await _contextRepo.GetHouseholdProfileByIdAsync(assistanceRequest.HouseholdProfileId.Value, ct)
            : null;

        var resolverResult = _shortageResolver.Resolve(
            resourceType.Id,
            resourceType.Name,
            new[]
            {
                new ShortageResolverRequest
                {
                    RequestId         = assistanceRequest.Id,
                    RequestedQuantity = unmetQuantity,
                    PriorityScore     = EffectivePriorityScore(assistanceRequest),
                    ReferenceLabel    = assistanceRequest.ReferenceNumber,
                    CandidateDepots   = remainingCandidates.AsReadOnly(),
                    AssistanceRequest = assistanceRequest,
                    HouseholdProfile  = hh,
                    ScoringWeights    = _defaultWeights,
                }
            });

        return resolverResult.Outcomes.Count > 0
            ? resolverResult.Outcomes[0].ProposedAlternatives
            : Array.Empty<ShortageAlternativeDto>();
    }

    private async Task EnsureWithinApprovedRecommendationDemandAsync(
        IReadOnlyList<ResourceAllocation> existingAllocations,
        decimal newQuantity,
        string referenceNumber,
        CancellationToken ct)
    {
        var recId = existingAllocations
            .Where(a => a.AiRecommendationId.HasValue)
            .Select(a => a.AiRecommendationId!.Value)
            .FirstOrDefault();

        if (recId == Guid.Empty)
            return;

        var rec = await _aiRepo.GetByIdAsync(recId, ct);
        var snapshot = rec is not null ? DeserializeProposalSnapshot(rec.OutputJson) : null;
        if (snapshot is null || snapshot.RequestedQuantity <= 0m)
            return;

        decimal existingTotal = SumActiveOrFulfilledQuantity(existingAllocations);
        if (existingTotal + newQuantity > snapshot.RequestedQuantity)
        {
            throw new AppException(422,
                $"Allocating {newQuantity:0.##} units would raise total allocated quantity ({existingTotal + newQuantity:0.##}) " +
                $"above the approved proposal demand ({snapshot.RequestedQuantity:0.##}) for request '{referenceNumber}'.");
        }
    }

    private static void ValidateResourceUnit(ResourceType resourceType, string? requestedUnit)
    {
        if (string.IsNullOrWhiteSpace(resourceType.Unit))
            throw new AppException(422, $"Resource type '{resourceType.Name}' has no canonical unit configured.");

        if (!string.IsNullOrWhiteSpace(requestedUnit) &&
            !string.Equals(requestedUnit.Trim(), resourceType.Unit.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(422,
                $"Unit mismatch: requested '{requestedUnit.Trim()}', but resource type '{resourceType.Name}' uses '{resourceType.Unit}'.");
        }
    }

    private static void EnsureCriticalAuthorizationIfNeeded(AssistanceRequest request, User actor)
    {
        bool isCritical = request.Priority == Priority.Critical
                       || request.DeclaredPriority == Priority.Critical
                       || (request.PriorityScore.HasValue && request.PriorityScore.Value >= 80m);

        if (isCritical && actor.Role != UserRole.EmergencyCoordinator)
            throw new AppException(403,
                $"Critical action authorization required: only EmergencyCoordinator may allocate or transition resources for Critical request '{request.ReferenceNumber}'.");
    }

    private async Task<(decimal DistanceKm, int Minutes)> ComputeRouteMetricsAsync(
        AssistanceRequest request,
        Warehouse warehouse,
        Dictionary<Guid, (decimal DistanceKm, int Minutes)> cache,
        CancellationToken ct)
    {
        if (cache.TryGetValue(warehouse.Id, out var cached))
            return cached;

        decimal km = 0m;
        int mins   = 0;

        if (request.Latitude.HasValue && request.Longitude.HasValue)
        {
            try
            {
                var route = await _mapService.GetRouteAsync(
                    warehouse.Latitude, warehouse.Longitude,
                    request.Latitude.Value, request.Longitude.Value,
                    ct);

                km   = route.DistanceKm;
                mins = route.DurationMinutes;
            }
            catch
            {
                km   = GeoDistance.CalculateKm(warehouse.Latitude, warehouse.Longitude, request.Latitude.Value, request.Longitude.Value);
                mins = Math.Max(5, (int)Math.Ceiling(km / 40m * 60m));
            }
        }

        var metrics = (km, mins);
        cache[warehouse.Id] = metrics;
        return metrics;
    }

    private static List<ApprovedAllocationSegmentInput> BuildApprovalSegments(
        ApproveAllocationRecommendationRequest request,
        StoredAllocationProposalSnapshot snapshot,
        decimal remainingDemand,
        HashSet<Guid> existingActiveByItem)
    {
        if (request.SelectedSegments is { Count: > 0 })
            return request.SelectedSegments;

        if (snapshot.RankedMatches.Count == 0)
            return new List<ApprovedAllocationSegmentInput>();

        var segments = new List<ApprovedAllocationSegmentInput>();
        decimal remaining = remainingDemand;

        foreach (var match in snapshot.RankedMatches)
        {
            if (remaining <= 0m) break;

            if (existingActiveByItem.Contains(match.ResourceId))
                continue;

            decimal desired = match.AllocatedQuantity > 0m
                ? Math.Min(match.AllocatedQuantity, remaining)
                : Math.Min(match.AvailableQuantity, remaining);

            if (desired <= 0m) continue;

            segments.Add(new ApprovedAllocationSegmentInput(match.ResourceId, desired));
            remaining = Math.Max(0m, remaining - desired);
        }

        return segments;
    }

    private static StoredAllocationProposalSnapshot? DeserializeProposalSnapshot(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonSerializer.Deserialize<StoredAllocationProposalSnapshot>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private static void EnsureRequestAllowsAllocationProposal(AssistanceRequest request)
    {
        if (request.Status is RequestStatus.Closed or RequestStatus.Rejected or RequestStatus.Merged or RequestStatus.Delivered)
        {
            throw new AppException(409,
                $"Cannot propose resource allocations for request '{request.ReferenceNumber}' in status '{request.Status}'.");
        }
    }

    private static void EnsureRequestEligibleForAllocation(AssistanceRequest request)
    {
        if (request.Status is not (RequestStatus.Approved or RequestStatus.Escalated or RequestStatus.Allocated))
        {
            throw new AppException(409,
                $"Request '{request.ReferenceNumber}' is in status '{request.Status}'. " +
                "Requests must be Approved, Escalated, or Allocated before reserving stock (Allocated is not treated as unverified approval).");
        }
    }

    private static void ValidateAllocationStatusTransition(AllocationStatus current, AllocationStatus target)
    {
        if (current == target)
            throw new AppException(409, $"Allocation is already in status '{current}'.");

        bool allowed = (current, target) switch
        {
            (AllocationStatus.Requested, AllocationStatus.Allocated)  => true,
            (AllocationStatus.Allocated, AllocationStatus.Dispatched) => true,
            (AllocationStatus.Dispatched, AllocationStatus.Delivered) => true,
            _                                                         => false,
        };

        if (!allowed)
            throw new AppException(409,
                $"Invalid allocation status transition from '{current}' to '{target}'.");
    }

    private async Task SyncRequestStatusFromAllocationTransitionAsync(
        AssistanceRequest assistanceRequest,
        Guid currentAllocationId,
        AllocationStatus targetAllocationStatus,
        User actor,
        DateTime now,
        CancellationToken ct)
    {
        RequestStatus? desiredRequestStatus = targetAllocationStatus switch
        {
            AllocationStatus.Allocated when assistanceRequest.Status is RequestStatus.Approved or RequestStatus.Escalated
                => RequestStatus.Allocated,
            AllocationStatus.Dispatched when assistanceRequest.Status is RequestStatus.Allocated or RequestStatus.Escalated
                => RequestStatus.Dispatched,
            AllocationStatus.Delivered when assistanceRequest.Status is RequestStatus.Dispatched or RequestStatus.Allocated or RequestStatus.Escalated
                => RequestStatus.Delivered,
            _ => null
        };

        if (!desiredRequestStatus.HasValue)
            return;

        if (desiredRequestStatus.Value == RequestStatus.Delivered)
        {
            var siblingAllocations = await _allocationRepo.GetByRequestIdAsync(assistanceRequest.Id, ct);
            bool anyRemaining = siblingAllocations.Any(a =>
                a.Id != currentAllocationId &&
                a.Status is AllocationStatus.Requested or AllocationStatus.Allocated or AllocationStatus.Dispatched);

            if (anyRemaining)
                return;

            var resourceRecs = await _aiRepo.ListAsync(
                requestId: assistanceRequest.Id,
                status:    null,
                type:      AiRecommendationType.ResourceMatch,
                ct:        ct);

            if (resourceRecs.Any(r => r.Status == RecommendationStatus.Pending))
            {
                await _historyRepo.AddAsync(new RequestHistory
                {
                    RequestId       = assistanceRequest.Id,
                    FromStatus      = assistanceRequest.Status,
                    ToStatus        = assistanceRequest.Status,
                    ChangedByUserId = actor.Id,
                    Note            = $"Allocation '{currentAllocationId}' delivered while a pending resource proposal awaits review; request remains open.",
                    TimestampUtc    = now,
                }, ct);
                return;
            }

            var approvedRecs = resourceRecs
                .Where(r => r.Status is RecommendationStatus.Approved or RecommendationStatus.Modified)
                .ToList();

            if (approvedRecs.Count > 0)
            {
                var requiredByRt = new Dictionary<Guid, decimal>();
                foreach (var rec in approvedRecs)
                {
                    var snap = DeserializeProposalSnapshot(rec.OutputJson);
                    if (snap is null || snap.ResourceTypeId == Guid.Empty || snap.RequestedQuantity <= 0m)
                        continue;

                    if (!requiredByRt.TryGetValue(snap.ResourceTypeId, out decimal existingReq) ||
                        snap.RequestedQuantity > existingReq)
                    {
                        requiredByRt[snap.ResourceTypeId] = snap.RequestedQuantity;
                    }
                }

                if (requiredByRt.Count > 0)
                {
                    var deliveredByRt = new Dictionary<Guid, decimal>();
                    var rtCache       = new Dictionary<Guid, Guid>();

                    foreach (var alloc in siblingAllocations)
                    {
                        bool isDelivered = alloc.Id == currentAllocationId || alloc.Status == AllocationStatus.Delivered;
                        if (!isDelivered)
                            continue;

                        if (!rtCache.TryGetValue(alloc.InventoryItemId, out Guid rtId))
                        {
                            var allocItem = await _inventoryRepo.GetByIdAsync(alloc.InventoryItemId, ct);
                            rtId = allocItem?.ResourceTypeId ?? Guid.Empty;
                            rtCache[alloc.InventoryItemId] = rtId;
                        }

                        if (rtId != Guid.Empty)
                            deliveredByRt[rtId] = deliveredByRt.GetValueOrDefault(rtId) + alloc.Quantity;
                    }

                    foreach (var (reqRtId, requiredQty) in requiredByRt)
                    {
                        decimal deliveredQty = deliveredByRt.GetValueOrDefault(reqRtId);
                        if (deliveredQty < requiredQty)
                        {
                            await _historyRepo.AddAsync(new RequestHistory
                            {
                                RequestId       = assistanceRequest.Id,
                                FromStatus      = assistanceRequest.Status,
                                ToStatus        = assistanceRequest.Status,
                                ChangedByUserId = actor.Id,
                                Note            = $"Partial delivery recorded ({deliveredQty:0.##}/{requiredQty:0.##} fulfilled); request remains open for remaining shortage.",
                                TimestampUtc    = now,
                            }, ct);
                            return;
                        }
                    }
                }
            }

            assistanceRequest.ClosedAtUtc ??= now;
        }

        var prev = assistanceRequest.Status;
        assistanceRequest.Status       = desiredRequestStatus.Value;
        assistanceRequest.UpdatedAtUtc = now;
        await _requestRepo.UpdateAsync(assistanceRequest, ct);

        await _historyRepo.AddAsync(new RequestHistory
        {
            RequestId       = assistanceRequest.Id,
            FromStatus      = prev,
            ToStatus        = desiredRequestStatus.Value,
            ChangedByUserId = actor.Id,
            Note            = $"Request status synchronized with allocation status '{targetAllocationStatus}'.",
            TimestampUtc    = now,
        }, ct);

        await _outbox.EnqueueAsync(
            AllocationEventTypes.RequestStatusChanged,
            new
            {
                id        = assistanceRequest.Id,
                from      = prev.ToString().ToLowerInvariant(),
                to        = desiredRequestStatus.Value.ToString().ToLowerInvariant(),
                changedBy = actor.FullName,
            },
            $"req-status:{assistanceRequest.Id}:{desiredRequestStatus.Value}:{Guid.NewGuid():N}",
            ct);
    }

    private async Task<ResourceAllocationDto> MapAllocationToDtoAsync(
        ResourceAllocation allocation,
        CancellationToken ct)
    {
        var item              = await _inventoryRepo.GetByIdAsync(allocation.InventoryItemId, ct);
        var assistanceRequest = await _requestRepo.GetByIdAsync(allocation.RequestId, ct);

        string allocatedBy = "System";
        if (allocation.AllocatedByUserId.HasValue)
        {
            var user = await _userRepo.GetByIdAsync(allocation.AllocatedByUserId.Value, ct);
            if (user is not null)
                allocatedBy = user.FullName;
        }

        return await BuildAllocationDtoAsync(allocation, item, assistanceRequest, allocatedBy, ct);
    }

    private async Task<ResourceAllocationDto> BuildAllocationDtoAsync(
        ResourceAllocation allocation,
        InventoryItem? item,
        AssistanceRequest? assistanceRequest,
        string allocatedBy,
        CancellationToken ct)
    {
        string resourceName = allocation.InventoryItemId.ToString();
        if (item is not null)
        {
            var rt = await _resourceTypeRepo.GetByIdAsync(item.ResourceTypeId, ct);
            if (rt is not null)
                resourceName = rt.Name;
        }

        var dispatch = await _dispatchRepo.GetByAllocationIdAsync(allocation.Id, ct);

        return new ResourceAllocationDto(
            Id:                        allocation.Id,
            ResourceId:                allocation.InventoryItemId,
            ResourceName:              resourceName,
            RequestId:                 allocation.RequestId,
            RequestReferenceNumber:    assistanceRequest?.ReferenceNumber,
            Quantity:                  allocation.Quantity,
            Status:                    allocation.Status,
            AllocatedBy:               allocatedBy,
            AllocatedAt:               allocation.CreatedAtUtc,
            DispatchedAt:              dispatch?.DispatchedAtUtc,
            DeliveredAt:               dispatch?.DeliveredAtUtc,
            Notes:                     allocation.Notes,
            AlternativeOfAllocationId: allocation.AlternativeOfAllocationId,
            AiRecommendationId:        allocation.AiRecommendationId,
            PriorityScoreAtAllocation: allocation.PriorityScoreAtAllocation,
            RecipientLabel:            allocation.RecipientLabel);
    }

    private static decimal SumActiveOrFulfilledQuantity(IReadOnlyList<ResourceAllocation> allocations) =>
        allocations
            .Where(a => a.Status is AllocationStatus.Allocated or AllocationStatus.Dispatched or AllocationStatus.Delivered)
            .Sum(a => a.Quantity);

    private static bool IsConcurrencyConflict(AppException ex) =>
        ex.StatusCode == 409 &&
        ex.Message.StartsWith(ConcurrencyConflictPrefix, StringComparison.Ordinal);

    private static decimal EffectivePriorityScore(AssistanceRequest request)
    {
        if (request.PriorityScore.HasValue)
            return request.PriorityScore.Value;

        return request.Priority switch
        {
            Priority.Critical => 100m,
            Priority.High     => 75m,
            Priority.Medium   => 50m,
            _                 => 25m
        };
    }

    private async Task EnqueueShortageDetectedEventAsync(
        Guid resourceTypeId,
        string resourceTypeName,
        IReadOnlyList<Guid> affectedRequestIds,
        decimal totalShortageQuantity,
        CancellationToken ct)
    {
        var payload = new ShortageDetectedEventPayload(
            ResourceTypeId:        resourceTypeId,
            ResourceType:          resourceTypeName,
            RequestIds:            affectedRequestIds,
            TotalShortageQuantity: totalShortageQuantity,
            DetectedAtUtc:         DateTime.UtcNow);

        await _outbox.EnqueueAsync(
            AllocationEventTypes.ShortageDetected,
            payload,
            $"shortage:{resourceTypeId}:{Guid.NewGuid():N}",
            ct);
    }
}
