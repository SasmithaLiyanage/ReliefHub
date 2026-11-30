using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Interfaces;

// ============================================================
//  Phase 3.6 – Dispatch Management Service Contract
// ============================================================

/// <summary>
/// Application service interface for scheduling, tracking, and completing
/// relief dispatch runs (Phase 3.6).
/// <para>
/// Delegates all allocation transitions and stock consumption/release strictly to
/// <see cref="IAllocationService"/> inside a single atomic transaction so stock
/// mutations are never duplicated.
/// </para>
/// </summary>
public interface IDispatchService
{
    /// <summary>Returns a paginated, filtered, sorted list of dispatch records.</summary>
    Task<PagedResult<DispatchRecordDto>> ListAsync(
        DispatchFilterParams filters,
        CancellationToken ct = default);

    /// <summary>Returns a single dispatch record by identifier, or throws 404.</summary>
    Task<DispatchRecordDto> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Returns the dispatch record linked to an allocation, or throws 404.</summary>
    Task<DispatchRecordDto> GetByAllocationIdAsync(Guid allocationId, CancellationToken ct = default);

    /// <summary>
    /// Schedules a new <see cref="ReliefHub.Domain.Entities.DispatchRecord"/> in
    /// <see cref="DispatchStatus.Scheduled"/> state for an eligible <c>Allocated</c> allocation.
    /// Prevents duplicate dispatch creation per allocation.
    /// Authorized under <c>ManageLogistics</c> (ResourceManager, EmergencyCoordinator).
    /// </summary>
    Task<DispatchRecordDto> CreateAsync(
        CreateDispatchRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Transitions a dispatch run along <c>Scheduled -&gt; InTransit -&gt; Delivered | Failed</c>
    /// inside an atomic transaction with bounded concurrency retry.
    /// Delegates to <see cref="IAllocationService.TransitionStatusInTransactionAsync"/> for
    /// <c>InTransit</c> / <c>Delivered</c> (consuming reserved stock once) and
    /// <see cref="IAllocationService.ReleaseAllocationStockInTransactionAsync"/> for <c>Failed</c>
    /// (releasing reserved stock once).
    /// </summary>
    Task<DispatchRecordDto> UpdateStatusAsync(
        Guid id,
        UpdateDispatchStatusRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);
}

// ============================================================
//  Phase 3.7a – Partner Resource Request Service Contract
// ============================================================

/// <summary>
/// Application service interface for inter-agency partner resource and coordination
/// requests, including integration with unresolved shortage alerts (Phase 3.7).
/// </summary>
public interface IPartnerRequestService
{
    /// <summary>
    /// Returns a paginated, filtered, sorted list of partner requests.
    /// Enforces <see cref="UserRole.PartnerOfficer"/> organisation scoping (only outgoing or incoming
    /// requests involving the caller's organisation are returned).
    /// </summary>
    Task<PagedResult<PartnerRequestDto>> ListAsync(
        PartnerRequestFilterParams filters,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Returns a single partner request by identifier, or throws 404.
    /// Enforces <see cref="UserRole.PartnerOfficer"/> organisation ownership (throws 403 for unrelated records).
    /// </summary>
    Task<PartnerRequestDto> GetByIdAsync(
        Guid id,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Issues a new partner request after validating organisations, crisis event,
    /// resource type, quantity, unit, and duplicate pending requests.
    /// Authorized for <see cref="UserRole.PartnerOfficer"/> (own org only) and <see cref="UserRole.EmergencyCoordinator"/>.
    /// </summary>
    Task<PartnerRequestDto> CreateAsync(
        CreatePartnerRequestInput request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Creates a <c>ResourceRequest</c> partner request directly from an unresolved shortage
    /// or alternative allocation recommendation, validating the linked assistance request,
    /// crisis event, partner organisation, resource type, quantity, and unit.
    /// </summary>
    Task<PartnerRequestDto> RaiseFromShortageAsync(
        RaisePartnerRequestFromShortageInput request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);

    /// <summary>
    /// Responds to a <c>Pending</c> partner request with <c>Accepted</c> or <c>Declined</c>.
    /// Enforces organisation authorization for <see cref="UserRole.PartnerOfficer"/> and
    /// prevents repeated terminal transitions.
    /// </summary>
    Task<PartnerRequestDto> RespondAsync(
        Guid id,
        RespondPartnerRequestInput request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default);
}

// ============================================================
//  Phase 3.7b – Logistics Summary Service Contract
// ============================================================

/// <summary>
/// Application service interface producing operational logistics summaries
/// (<c>GET /api/logistics/summary</c>) using unpaginated, unit-aware aggregations (Phase 3.7).
/// </summary>
public interface ILogisticsSummaryService
{
    /// <summary>
    /// Returns aggregated warehouse, resource-type, unit-safe inventory, active shortage,
    /// allocation, and dispatch statistics optionally scoped to a crisis event.
    /// </summary>
    Task<LogisticsSummaryDto> GetSummaryAsync(
        Guid? crisisEventId = null,
        CancellationToken ct = default);
}
