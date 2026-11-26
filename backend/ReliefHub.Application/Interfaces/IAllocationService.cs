using System.ComponentModel.DataAnnotations;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

// ============================================================
//  Phase 3.5 – Module C–specific HITL Approval Contracts
// ============================================================

/// <summary>
/// Selected inventory segment and quantity specified when approving or modifying
/// an AI resource allocation recommendation (supports multi-warehouse splits).
/// </summary>
public record ApprovedAllocationSegmentInput(
    [Required] Guid InventoryItemId,
    [Range(0.01, 10000000, ErrorMessage = "Allocated segment quantity must be positive.")] decimal Quantity);

/// <summary>
/// Request payload for Human-in-the-Loop (HITL) decision on a <c>ResourceMatch</c>
/// <see cref="ReliefHub.Domain.Entities.AiRecommendation"/>.
/// </summary>
public record ApproveAllocationRecommendationRequest
{
    /// <summary>
    /// Decision action (<see cref="DecisionType.Approve"/>, <see cref="DecisionType.Modify"/>,
    /// <see cref="DecisionType.Reject"/>, or <see cref="DecisionType.Defer"/>).
    /// </summary>
    [Required]
    public DecisionType Decision { get; init; } = DecisionType.Approve;

    /// <summary>
    /// Optional explicit warehouse/inventory segments when modifying the AI recommendation
    /// or splitting across multiple warehouses. Required for <see cref="DecisionType.Modify"/>.
    /// When omitted on <see cref="DecisionType.Approve"/>, the ranked proposal candidates are used.
    /// </summary>
    public List<ApprovedAllocationSegmentInput>? SelectedSegments { get; init; }

    /// <summary>
    /// Whether partial fulfillment is permitted if combined eligible stock is below
    /// remaining request demand (default true).
    /// </summary>
    public bool AllowPartial { get; init; } = true;

    /// <summary>Optional allocation operational notes saved on created allocation records.</summary>
    [MaxLength(1000)]
    public string? Notes { get; init; }

    /// <summary>Optional recipient label override on created allocation records.</summary>
    [MaxLength(200)]
    public string? RecipientLabel { get; init; }

    /// <summary>Justification reason recorded in the HITL <c>HumanDecision</c> and audit log.</summary>
    [MaxLength(1000)]
    public string? Reason { get; init; }
}

/// <summary>
/// Outcome of an HITL decision on a <c>ResourceMatch</c> AI recommendation,
/// returning all atomically created <see cref="ResourceAllocationDto"/> segments and any
/// remaining live shortage alternatives.
/// </summary>
public record AllocationApprovalResultDto(
    Guid RecommendationId,
    Guid HumanDecisionId,
    RecommendationStatus RecommendationStatus,
    Guid RequestId,
    decimal RequestedQuantity,
    decimal TotalAllocatedQuantity,
    decimal RemainingShortageQuantity,
    bool IsPartial,
    IReadOnlyList<ResourceAllocationDto> Allocations,
    IReadOnlyList<ShortageAlternativeDto> RemainingAlternatives,
    string Summary);

// ============================================================
//  Phase 3.5 – Allocation & Approval Service Contract
// ============================================================

/// <summary>
/// Application service interface for resource allocation proposals, Human-in-the-Loop (HITL)
/// approval with atomic stock reservation, shortage resolution, and allocation lifecycle management
/// (Phase 3.5).
/// <para>
/// Acts as the single owner for allocation lifecycle transitions and allocation-triggered stock
/// reservation, consumption, and release so Phase 3.6 dispatch workflows delegate here rather
/// than invoking inventory consumption/release independently.
/// </para>
/// </summary>
public interface IAllocationService
{
    /// <summary>
    /// Evaluates eligible active warehouses and inventory using <see cref="IAllocationStrategy"/>,
    /// household vulnerability from <see cref="ILogisticsContextRepository.GetHouseholdProfileByIdAsync"/>,
    /// and <see cref="IMapService"/> (with <c>GeoDistance</c> fallback), detects shortages, and
    /// records a <c>Pending</c> <c>AiRecommendation</c> of type <c>ResourceMatch</c>.
    /// Validates <c>RequestId</c>, <c>ResourceTypeId</c>, <c>RequestedQuantity</c>, and <c>Unit</c>.
    /// Does not reserve stock or create allocations.
    /// </summary>
    Task<AllocationProposalResultDto> ProposeAsync(
        ProposeAllocationRequest request,
        Guid actorId,
        UserRole actorRole,
        AllocationScoringWeights? weights = null,
        CancellationToken ct = default);

    /// <summary>
    /// Executes Human-in-the-Loop approval (or modify/reject/defer) of a pending
    /// <c>ResourceMatch</c> <c>AiRecommendation</c>. Uses atomic compare-and-set claim and bounded
    /// transaction retries with persistence tracking reset on concurrency conflict.
    /// </summary>
    Task<AllocationApprovalResultDto> DecideRecommendationAsync(
        Guid recommendationId,
        ApproveAllocationRecommendationRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Creates a direct resource allocation (<c>POST /api/allocations</c>) and reserves
    /// inventory atomically in one transaction with bounded retry.
    /// Enforces request eligibility, HITL pending-recommendation guard, critical authorization,
    /// unit matching, duplicate prevention, and demand cap checks.
    /// </summary>
    Task<ResourceAllocationDto> CreateDirectAllocationAsync(
        CreateAllocationRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Resolves a batch of competing urgent requests for a single resource type in descending
    /// priority order via <see cref="ReliefHub.Application.Services.Logistics.ShortageResolver"/>.
    /// Incorporates actual <c>HouseholdProfile</c> vulnerability data.
    /// When <paramref name="commitAllocations"/> is true, validates HITL/critical rules, caps
    /// allocations to remaining request demand, persists multi-warehouse segments with
    /// <c>AlternativeOfAllocationId</c> links, and reserves inventory atomically in one transaction.
    /// </summary>
    Task<BatchShortageResolveResultDto> ResolveShortagesAsync(
        BatchShortageResolveRequest request,
        Guid actorId,
        UserRole actorRole,
        bool commitAllocations = false,
        AllocationScoringWeights? weights = null,
        CancellationToken ct = default);

    /// <summary>Returns a paginated, filtered, searched (applied before pagination), and sorted list of allocations.</summary>
    Task<PagedResult<ResourceAllocationDto>> ListAsync(
        AllocationFilterParams filters,
        CancellationToken ct = default);

    /// <summary>Returns a single resource allocation by identifier, or throws 404.</summary>
    Task<ResourceAllocationDto> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Transitions an allocation status along valid lifecycle transitions with bounded concurrency retries:
    /// <c>Requested -> Allocated</c> (reserves stock), <c>Allocated -> Dispatched</c>,
    /// and <c>Dispatched -> Delivered</c> (consumes reserved stock).
    /// </summary>
    Task<ResourceAllocationDto> UpdateStatusAsync(
        Guid id,
        UpdateAllocationStatusRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Single-owner transaction-participating transition method intended for Phase 3.6
    /// <c>DispatchService</c> (and reused by <see cref="UpdateStatusAsync"/>).
    /// Transitions allocation state and performs stock reservation/consumption once inside
    /// the caller's active transaction without nested transactions or premature commits.
    /// </summary>
    Task<ResourceAllocationDto> TransitionStatusInTransactionAsync(
        Guid allocationId,
        AllocationStatus targetStatus,
        string? notes,
        Guid actorId,
        CancellationToken ct = default);

    /// <summary>
    /// Single-owner transaction-participating reservation release method intended for Phase 3.6
    /// dispatch failures/cancellations. Prevents duplicate releases by verifying allocation state
    /// and transitioning back to <see cref="AllocationStatus.Requested"/> (unreserved) inside the
    /// caller's active transaction.
    /// </summary>
    Task<ResourceAllocationDto> ReleaseAllocationStockInTransactionAsync(
        Guid allocationId,
        string? reason,
        Guid actorId,
        CancellationToken ct = default);
}
