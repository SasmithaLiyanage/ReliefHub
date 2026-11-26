using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Logistics;

/// <summary>Dispatch lifecycle domain event type constants (Observer pattern).</summary>
public static class DispatchEventTypes
{
    public const string DispatchScheduled     = "DispatchScheduled";
    public const string DispatchStatusChanged = "DispatchStatusChanged";
}

/// <summary>
/// Repository + Observer pattern: Application service managing relief dispatch runs
/// (<see cref="DispatchStatus.Scheduled"/> -&gt; <see cref="DispatchStatus.InTransit"/> -&gt;
/// <see cref="DispatchStatus.Delivered"/> | <see cref="DispatchStatus.Failed"/>).
/// <para>
/// <b>Single-owner stock lifecycle:</b> <see cref="DispatchService"/> NEVER consumes or releases
/// inventory directly. All allocation transitions, inventory consumption on delivery, and
/// reservation release on failed dispatch execute inside the same atomic transaction through
/// <see cref="IAllocationService.TransitionStatusInTransactionAsync"/> and
/// <see cref="IAllocationService.ReleaseAllocationStockInTransactionAsync"/>.
/// </para>
/// <para>
/// <b>Recovery procedure for failed or partial dispatches:</b> When a dispatch transitions to
/// <see cref="DispatchStatus.Failed"/>, the linked allocation reservation is released once and
/// transitioned back to <see cref="AllocationStatus.Requested"/> (and the parent assistance request
/// is escalated to <see cref="RequestStatus.Escalated"/> when no other active allocations remain).
/// Coordinators recover by re-proposing (<c>IAllocationService.ProposeAsync</c>), creating a fresh
/// direct allocation from an alternate depot, or raising a partner request via
/// <c>IPartnerRequestService.RaiseFromShortageAsync</c>.
/// </para>
/// </summary>
public class DispatchService : IDispatchService
{
    private const int DefaultMaxRetries = 3;
    private const string ConcurrencyConflictPrefix = "Concurrency conflict:";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IDispatchRecordRepository     _dispatchRepo;
    private readonly IResourceAllocationRepository _allocationRepo;
    private readonly IAssistanceRequestRepository  _requestRepo;
    private readonly IInventoryRepository          _inventoryRepo;
    private readonly IWarehouseRepository          _warehouseRepo;
    private readonly IAllocationService            _allocationService;
    private readonly ILogisticsContextRepository   _contextRepo;
    private readonly IMapService                   _mapService;
    private readonly IUserRepository               _userRepo;
    private readonly IUnitOfWork                   _uow;
    private readonly IAuditService                 _auditService;
    private readonly IOutbox                       _outbox;

    /// <summary>Initialises <see cref="DispatchService"/> with all required dependencies.</summary>
    public DispatchService(
        IDispatchRecordRepository     dispatchRepo,
        IResourceAllocationRepository allocationRepo,
        IAssistanceRequestRepository  requestRepo,
        IInventoryRepository          inventoryRepo,
        IWarehouseRepository          warehouseRepo,
        IAllocationService            allocationService,
        ILogisticsContextRepository   contextRepo,
        IMapService                   mapService,
        IUserRepository               userRepo,
        IUnitOfWork                   uow,
        IAuditService                 auditService,
        IOutbox                       outbox)
    {
        _dispatchRepo      = dispatchRepo;
        _allocationRepo    = allocationRepo;
        _requestRepo       = requestRepo;
        _inventoryRepo     = inventoryRepo;
        _warehouseRepo     = warehouseRepo;
        _allocationService = allocationService;
        _contextRepo       = contextRepo;
        _mapService        = mapService;
        _userRepo          = userRepo;
        _uow               = uow;
        _auditService      = auditService;
        _outbox            = outbox;
    }

    // ================================================================
    //  Read operations
    // ================================================================

    /// <summary>Returns a paginated, filtered, sorted list of dispatch records.</summary>
    public async Task<PagedResult<DispatchRecordDto>> ListAsync(
        DispatchFilterParams filters,
        CancellationToken ct = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(filters.Page, filters.PageSize);

        var (items, total) = await _dispatchRepo.ListAsync(
            resourceAllocationId: filters.ResourceAllocationId,
            status:               filters.Status,
            search:               filters.DriverSearch?.Trim(),
            page:                 page,
            pageSize:             pageSize,
            sortBy:               filters.SortBy,
            sortDescending:       filters.SortDescending,
            ct:                   ct);

        var dtos = items.Select(MapToDto).ToList().AsReadOnly();
        return new PagedResult<DispatchRecordDto>(dtos, total, page, pageSize);
    }

    /// <summary>Returns a dispatch record by identifier. Throws 404 when not found.</summary>
    public async Task<DispatchRecordDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var record = await _dispatchRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, $"Dispatch record '{id}' was not found.");

        return MapToDto(record);
    }

    /// <summary>Returns the dispatch record linked to an allocation identifier. Throws 404 when not found.</summary>
    public async Task<DispatchRecordDto> GetByAllocationIdAsync(Guid allocationId, CancellationToken ct = default)
    {
        var record = await _dispatchRepo.GetByAllocationIdAsync(allocationId, ct)
            ?? throw new AppException(404, $"No dispatch record found for allocation '{allocationId}'.");

        return MapToDto(record);
    }

    // ================================================================
    //  Create / Schedule Dispatch
    // ================================================================

    /// <summary>
    /// Creates a new <see cref="DispatchRecord"/> in <see cref="DispatchStatus.Scheduled"/> status
    /// for an <see cref="AllocationStatus.Allocated"/> allocation inside a transaction.
    /// Prevents duplicate dispatches per allocation and enriches missing route distance/duration
    /// via <see cref="IMapService"/> with <see cref="GeoDistance"/> fallback.
    /// </summary>
    public async Task<DispatchRecordDto> CreateAsync(
        CreateDispatchRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        ValidateCreateRequest(request);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            // Serialize concurrent dispatch scheduling attempts against the same allocation row
            await _contextRepo.LockAllocationForDispatchAsync(request.ResourceAllocationId, innerCt);

            var allocation = await _allocationRepo.GetByIdAsync(request.ResourceAllocationId, innerCt)
                ?? throw new AppException(404, $"Resource allocation '{request.ResourceAllocationId}' was not found.");

            if (allocation.Status != AllocationStatus.Allocated)
                throw new AppException(409,
                    $"Allocation '{allocation.Id}' is in status '{allocation.Status}'. " +
                    "Only Allocated (stock-reserved) allocations can be scheduled for dispatch.");

            if (allocation.Quantity <= 0m)
                throw new AppException(422, $"Allocation '{allocation.Id}' has invalid quantity ({allocation.Quantity}).");

            var assistanceRequest = await _requestRepo.GetByIdAsync(allocation.RequestId, innerCt)
                ?? throw new AppException(404, $"Assistance request '{allocation.RequestId}' was not found.");

            if (assistanceRequest.Status is RequestStatus.Closed or RequestStatus.Rejected or RequestStatus.Merged or RequestStatus.Delivered)
                throw new AppException(409,
                    $"Cannot schedule dispatch for assistance request '{assistanceRequest.ReferenceNumber}' in status '{assistanceRequest.Status}'.");

            var existingDispatch = await _dispatchRepo.GetByAllocationIdAsync(allocation.Id, innerCt);
            if (existingDispatch is not null && existingDispatch.Status != DispatchStatus.Failed)
                throw new AppException(409,
                    $"A dispatch record ('{existingDispatch.Id}', status '{existingDispatch.Status}') already exists for allocation '{allocation.Id}'.");

            var (routeKm, estimatedMins) = await ResolveRouteEstimateAsync(
                allocation, assistanceRequest, request.RouteDistanceKm, request.EstimatedMinutes, innerCt);

            var record = new DispatchRecord
            {
                Id                   = Guid.NewGuid(),
                ResourceAllocationId = allocation.Id,
                VehicleDescription   = request.VehicleDescription.Trim(),
                DriverName           = request.DriverName.Trim(),
                DriverPhone          = request.DriverPhone.Trim(),
                Status               = DispatchStatus.Scheduled,
                DispatchedAtUtc      = null,
                DeliveredAtUtc       = null,
                RouteDistanceKm      = routeKm,
                EstimatedMinutes     = estimatedMins,
                Notes                = request.Notes?.Trim(),
            };

            await _dispatchRepo.AddAsync(record, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "DISPATCH_SCHEDULED", "DispatchRecord", record.Id.ToString(),
                $"Scheduled dispatch for allocation '{allocation.Id}' (request {assistanceRequest.ReferenceNumber}, qty {allocation.Quantity:0.##}) via {record.VehicleDescription} / {record.DriverName}.",
                newValue: JsonSerializer.Serialize(MapToDto(record), JsonOptions),
                ct: innerCt);

            await _outbox.EnqueueAsync(
                DispatchEventTypes.DispatchScheduled,
                new
                {
                    dispatchId = record.Id,
                    allocationId = record.ResourceAllocationId,
                    requestId = assistanceRequest.Id,
                    vehicle = record.VehicleDescription,
                    driverName = record.DriverName,
                    routeDistanceKm = record.RouteDistanceKm,
                    estimatedMinutes = record.EstimatedMinutes,
                    status = record.Status.ToString().ToLowerInvariant(),
                    scheduledAtUtc = DateTime.UtcNow,
                },
                $"dispatch-sched:{record.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);
            return MapToDto(record);
        }, ct);
    }

    // ================================================================
    //  Update Dispatch Status (Atomic with Allocation & Inventory)
    // ================================================================

    /// <summary>
    /// Transitions a dispatch record along <c>Scheduled -&gt; InTransit -&gt; Delivered | Failed</c>
    /// inside an atomic transaction with bounded concurrency retry and tracking reset.
    /// Rejects repeated terminal-state transitions (<c>Delivered</c>, <c>Failed</c>) with 409 Conflict.
    /// Delegates allocation transitions, delivery stock consumption, and failure reservation
    /// release exclusively to <see cref="IAllocationService"/>.
    /// </summary>
    public async Task<DispatchRecordDto> UpdateStatusAsync(
        Guid id,
        UpdateDispatchStatusRequest request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.ResourceManager, UserRole.EmergencyCoordinator);

        if (!Enum.IsDefined(request.Status))
            throw new AppException(400, $"Invalid dispatch status '{request.Status}'.");

        for (int attempt = 1; attempt <= DefaultMaxRetries; attempt++)
        {
            try
            {
                return await _uow.ExecuteInTransactionAsync(async innerCt =>
                {
                    var initialDispatch = await _dispatchRepo.GetByIdAsync(id, innerCt)
                        ?? throw new AppException(404, $"Dispatch record '{id}' was not found.");

                    // Acquire row lock on parent allocation before clearing tracking so any concurrent
                    // status transition is observed from fresh committed state instead of ChangeTracker cache.
                    await _contextRepo.LockAllocationForDispatchAsync(initialDispatch.ResourceAllocationId, innerCt);
                    await _contextRepo.ResetTrackingAsync(innerCt);

                    var dispatch = await _dispatchRepo.GetByIdAsync(id, innerCt)
                        ?? throw new AppException(404, $"Dispatch record '{id}' was not found.");

                    ValidateStatusTransition(dispatch.Status, request.Status);

                    var prevStatus = dispatch.Status;
                    var effectiveTime = request.TimestampUtc ?? DateTime.UtcNow;

                    if (request.Status == DispatchStatus.InTransit)
                    {
                        dispatch.Status          = DispatchStatus.InTransit;
                        dispatch.DispatchedAtUtc = effectiveTime;

                        await _allocationService.TransitionStatusInTransactionAsync(
                            dispatch.ResourceAllocationId,
                            AllocationStatus.Dispatched,
                            request.Notes,
                            actor.Id,
                            innerCt);
                    }
                    else if (request.Status == DispatchStatus.Delivered)
                    {
                        if (dispatch.DispatchedAtUtc.HasValue && effectiveTime < dispatch.DispatchedAtUtc.Value)
                            throw new AppException(422,
                                "DeliveredAtUtc timestamp cannot be earlier than DispatchedAtUtc.");

                        dispatch.Status         = DispatchStatus.Delivered;
                        dispatch.DeliveredAtUtc = effectiveTime;

                        // Single-owner consumption: consumes reserved inventory once and syncs request
                        await _allocationService.TransitionStatusInTransactionAsync(
                            dispatch.ResourceAllocationId,
                            AllocationStatus.Delivered,
                            request.Notes,
                            actor.Id,
                            innerCt);
                    }
                    else if (request.Status == DispatchStatus.Failed)
                    {
                        dispatch.Status = DispatchStatus.Failed;

                        // Single-owner release: releases reserved inventory once and escalates request if needed
                        await _allocationService.ReleaseAllocationStockInTransactionAsync(
                            dispatch.ResourceAllocationId,
                            string.IsNullOrWhiteSpace(request.Notes) ? "Dispatch run failed" : request.Notes,
                            actor.Id,
                            innerCt);
                    }

                    if (!string.IsNullOrWhiteSpace(request.Notes))
                    {
                        dispatch.Notes = string.IsNullOrWhiteSpace(dispatch.Notes)
                            ? request.Notes.Trim()
                            : $"{dispatch.Notes} | {request.Notes.Trim()}";
                    }

                    await _dispatchRepo.UpdateAsync(dispatch, innerCt);

                    await _auditService.RecordAsync(
                        actor.Id, actor.FullName, actor.Role.ToString(),
                        "DISPATCH_STATUS_CHANGED", "DispatchRecord", dispatch.Id.ToString(),
                        $"Dispatch transitioned from {prevStatus} to {dispatch.Status}. Note: {request.Notes ?? "none"}.",
                        originalValue: prevStatus.ToString(),
                        newValue: dispatch.Status.ToString(),
                        ct: innerCt);

                    await _outbox.EnqueueAsync(
                        DispatchEventTypes.DispatchStatusChanged,
                        new
                        {
                            dispatchId = dispatch.Id,
                            allocationId = dispatch.ResourceAllocationId,
                            fromStatus = prevStatus.ToString().ToLowerInvariant(),
                            toStatus = dispatch.Status.ToString().ToLowerInvariant(),
                            dispatchedAtUtc = dispatch.DispatchedAtUtc,
                            deliveredAtUtc = dispatch.DeliveredAtUtc,
                            updatedAtUtc = DateTime.UtcNow,
                        },
                        $"dispatch-status:{dispatch.Id}:{dispatch.Status}:{Guid.NewGuid():N}",
                        innerCt);

                    await _uow.SaveChangesAsync(innerCt);
                    return MapToDto(dispatch);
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
                    $"Could not update dispatch '{id}' status to '{request.Status}' after {DefaultMaxRetries} attempt(s) due to concurrent modification.");
            }
        }

        throw new AppException(409, $"Could not update dispatch '{id}' status.");
    }

    // ================================================================
    //  Helpers & Validation
    // ================================================================

    private static void ValidateCreateRequest(CreateDispatchRequest request)
    {
        if (request.ResourceAllocationId == Guid.Empty)
            throw new AppException(422, "A valid ResourceAllocationId is required.");

        if (string.IsNullOrWhiteSpace(request.VehicleDescription))
            throw new AppException(422, "Vehicle description is required.");

        if (request.VehicleDescription.Trim().Length > 100)
            throw new AppException(422, "Vehicle description cannot exceed 100 characters.");

        if (string.IsNullOrWhiteSpace(request.DriverName))
            throw new AppException(422, "Driver name is required.");

        if (request.DriverName.Trim().Length > 100)
            throw new AppException(422, "Driver name cannot exceed 100 characters.");

        if (string.IsNullOrWhiteSpace(request.DriverPhone))
            throw new AppException(422, "Driver phone number is required.");

        if (request.DriverPhone.Trim().Length > 30)
            throw new AppException(422, "Driver phone cannot exceed 30 characters.");

        if (request.RouteDistanceKm is < 0m)
            throw new AppException(422, "RouteDistanceKm cannot be negative.");

        if (request.EstimatedMinutes is < 0)
            throw new AppException(422, "EstimatedMinutes cannot be negative.");
    }

    private static void ValidateStatusTransition(DispatchStatus current, DispatchStatus target)
    {
        if (current is DispatchStatus.Delivered or DispatchStatus.Failed)
            throw new AppException(409,
                $"Dispatch is already in terminal state '{current}' and cannot transition to '{target}'.");

        if (current == target)
            throw new AppException(409, $"Dispatch is already in status '{current}'.");

        bool allowed = (current, target) switch
        {
            (DispatchStatus.Scheduled, DispatchStatus.InTransit) => true,
            (DispatchStatus.InTransit, DispatchStatus.Delivered) => true,
            (DispatchStatus.InTransit, DispatchStatus.Failed)    => true,
            _                                                    => false,
        };

        if (!allowed)
            throw new AppException(409,
                $"Invalid dispatch status transition from '{current}' to '{target}'. " +
                "Allowed lifecycle: Scheduled -> InTransit -> Delivered or Failed.");
    }

    private async Task<(decimal? RouteKm, int? EstimatedMins)> ResolveRouteEstimateAsync(
        ResourceAllocation allocation,
        AssistanceRequest assistanceRequest,
        decimal? suppliedKm,
        int? suppliedMinutes,
        CancellationToken ct)
    {
        if (suppliedKm.HasValue && suppliedMinutes.HasValue)
            return (suppliedKm, suppliedMinutes);

        if (!assistanceRequest.Latitude.HasValue || !assistanceRequest.Longitude.HasValue)
            return (suppliedKm, suppliedMinutes);

        var item = await _inventoryRepo.GetByIdAsync(allocation.InventoryItemId, ct);
        if (item is null)
            return (suppliedKm, suppliedMinutes);

        var warehouse = await _warehouseRepo.GetByIdAsync(item.WarehouseId, ct);
        if (warehouse is null)
            return (suppliedKm, suppliedMinutes);

        decimal computedKm;
        int     computedMins;

        try
        {
            var route = await _mapService.GetRouteAsync(
                warehouse.Latitude, warehouse.Longitude,
                assistanceRequest.Latitude.Value, assistanceRequest.Longitude.Value,
                ct);
            computedKm   = route.DistanceKm;
            computedMins = route.DurationMinutes;
        }
        catch
        {
            computedKm   = GeoDistance.CalculateKm(
                warehouse.Latitude, warehouse.Longitude,
                assistanceRequest.Latitude.Value, assistanceRequest.Longitude.Value);
            computedMins = Math.Max(5, (int)Math.Ceiling(computedKm / 40m * 60m));
        }

        return (suppliedKm ?? computedKm, suppliedMinutes ?? computedMins);
    }

    private static bool IsConcurrencyConflict(AppException ex) =>
        ex.StatusCode == 409 &&
        ex.Message.StartsWith(ConcurrencyConflictPrefix, StringComparison.Ordinal);

    private static DispatchRecordDto MapToDto(DispatchRecord r) =>
        new(
            Id:                   r.Id,
            ResourceAllocationId: r.ResourceAllocationId,
            VehicleDescription:   r.VehicleDescription,
            DriverName:           r.DriverName,
            DriverPhone:          r.DriverPhone,
            Status:               r.Status,
            DispatchedAtUtc:      r.DispatchedAtUtc,
            DeliveredAtUtc:       r.DeliveredAtUtc,
            RouteDistanceKm:      r.RouteDistanceKm,
            EstimatedMinutes:     r.EstimatedMinutes,
            Notes:                r.Notes);
}
