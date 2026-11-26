using System.Text.Json;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Logistics;

/// <summary>Partner coordination domain event type constants (Observer pattern).</summary>
public static class PartnerEventTypes
{
    public const string PartnerRequestCreated   = "PartnerRequestCreated";
    public const string PartnerRequestResponded = "PartnerRequestResponded";
}

/// <summary>
/// Repository + Observer pattern: Application service managing inter-agency partner requests
/// (<see cref="PartnerRequest"/>) including validation, shortage-driven escalation,
/// duplicate prevention, response lifecycle, Outbox event publishing, and auditing.
/// </summary>
public class PartnerRequestService : IPartnerRequestService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IPartnerRequestRepository     _partnerRepo;
    private readonly IResourceTypeRepository       _resourceTypeRepo;
    private readonly IAssistanceRequestRepository  _requestRepo;
    private readonly IResourceAllocationRepository _allocationRepo;
    private readonly ILogisticsContextRepository   _contextRepo;
    private readonly IUserRepository               _userRepo;
    private readonly IUnitOfWork                   _uow;
    private readonly IAuditService                 _auditService;
    private readonly IOutbox                       _outbox;

    /// <summary>Initialises <see cref="PartnerRequestService"/> with all required dependencies.</summary>
    public PartnerRequestService(
        IPartnerRequestRepository     partnerRepo,
        IResourceTypeRepository       resourceTypeRepo,
        IAssistanceRequestRepository  requestRepo,
        IResourceAllocationRepository allocationRepo,
        ILogisticsContextRepository   contextRepo,
        IUserRepository               userRepo,
        IUnitOfWork                   uow,
        IAuditService                 auditService,
        IOutbox                       outbox)
    {
        _partnerRepo      = partnerRepo;
        _resourceTypeRepo = resourceTypeRepo;
        _requestRepo      = requestRepo;
        _allocationRepo   = allocationRepo;
        _contextRepo      = contextRepo;
        _userRepo         = userRepo;
        _uow              = uow;
        _auditService     = auditService;
        _outbox           = outbox;
    }

    // ================================================================
    //  Read operations
    // ================================================================

    /// <summary>
    /// Returns a paginated, filtered, sorted list of partner requests.
    /// Scopes <see cref="UserRole.PartnerOfficer"/> callers to requests involving their own organisation.
    /// </summary>
    public async Task<PagedResult<PartnerRequestDto>> ListAsync(
        PartnerRequestFilterParams filters,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.PartnerOfficer, UserRole.EmergencyCoordinator);

        Guid? involvedOrgId = null;
        if (actor.Role == UserRole.PartnerOfficer)
        {
            if (!actor.OrganisationId.HasValue)
                throw new AppException(403,
                    "PartnerOfficer must be assigned to an organisation to view partner requests.");

            involvedOrgId = actor.OrganisationId.Value;
        }

        var (page, pageSize) = PaginationHelper.Normalize(filters.Page, filters.PageSize);

        var (items, total) = await _partnerRepo.ListAsync(
            crisisEventId:          filters.CrisisEventId,
            toOrganisationId:       filters.ToOrganisationId,
            fromOrganisationId:     filters.FromOrganisationId,
            type:                   filters.Type,
            status:                 filters.Status,
            search:                 filters.Search?.Trim(),
            page:                   page,
            pageSize:               pageSize,
            sortBy:                 filters.SortBy,
            sortDescending:         filters.SortDescending,
            ct:                     ct,
            involvedOrganisationId: involvedOrgId);

        if (items.Count == 0)
            return new PagedResult<PartnerRequestDto>(Array.Empty<PartnerRequestDto>(), total, page, pageSize);

        // Cache lookups across page items to avoid N+1 duplicate DB queries
        var orgCache    = new Dictionary<Guid, string>();
        var rtCache     = new Dictionary<Guid, string>();
        var crisisCache = new Dictionary<Guid, string>();
        var userCache   = new Dictionary<Guid, string>();

        var dtos = new List<PartnerRequestDto>(items.Count);
        foreach (var pr in items)
        {
            dtos.Add(await MapToDtoAsync(pr, orgCache, rtCache, crisisCache, userCache, ct));
        }

        return new PagedResult<PartnerRequestDto>(dtos.AsReadOnly(), total, page, pageSize);
    }

    /// <summary>
    /// Returns a single partner request by identifier. Throws 404 when not found, or 403 if a
    /// <see cref="UserRole.PartnerOfficer"/> attempts to view another organisation's record.
    /// </summary>
    public async Task<PartnerRequestDto> GetByIdAsync(
        Guid id,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.PartnerOfficer, UserRole.EmergencyCoordinator);

        var entity = await _partnerRepo.GetByIdAsync(id, ct)
            ?? throw new AppException(404, $"Partner request '{id}' was not found.");

        if (actor.Role == UserRole.PartnerOfficer)
        {
            if (!actor.OrganisationId.HasValue)
                throw new AppException(403,
                    "PartnerOfficer must be assigned to an organisation to view partner requests.");

            if (entity.RequestingOrganisationId != actor.OrganisationId.Value &&
                entity.PartnerOrganisationId != actor.OrganisationId.Value)
            {
                throw new AppException(403,
                    "PartnerOfficer may only view partner requests involving their own organisation.");
            }
        }

        return await MapToDtoAsync(
            entity,
            new Dictionary<Guid, string>(),
            new Dictionary<Guid, string>(),
            new Dictionary<Guid, string>(),
            new Dictionary<Guid, string>(),
            ct);
    }

    // ================================================================
    //  Create Partner Request
    // ================================================================

    /// <summary>
    /// Creates an inter-agency partner request inside a transaction.
    /// Authorized for <see cref="UserRole.PartnerOfficer"/> and
    /// <see cref="UserRole.EmergencyCoordinator"/>.
    /// Prevents self-requests, missing entities, unit mismatches, and duplicate pending requests.
    /// </summary>
    public async Task<PartnerRequestDto> CreateAsync(
        CreatePartnerRequestInput request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.PartnerOfficer, UserRole.EmergencyCoordinator);

        return await CreateCoreAsync(request, actor, assistanceRequest: null, linkedAllocation: null, ct);
    }

    /// <summary>
    /// Raises a <see cref="PartnerRequestType.ResourceRequest"/> directly from an unresolved
    /// assistance-request shortage or alternative allocation context.
    /// </summary>
    public async Task<PartnerRequestDto> RaiseFromShortageAsync(
        RaisePartnerRequestFromShortageInput request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.PartnerOfficer, UserRole.EmergencyCoordinator);

        if (request.AssistanceRequestId == Guid.Empty)
            throw new AppException(422, "A valid AssistanceRequestId is required.");

        if (request.ResourceTypeId == Guid.Empty)
            throw new AppException(422, "A valid ResourceTypeId is required.");

        if (request.ShortageQuantity <= 0m)
            throw new AppException(422, "ShortageQuantity must be greater than zero.");

        var assistanceRequest = await _requestRepo.GetByIdAsync(request.AssistanceRequestId, ct)
            ?? throw new AppException(404, $"Assistance request '{request.AssistanceRequestId}' was not found.");

        if (assistanceRequest.Status is RequestStatus.Closed or RequestStatus.Rejected or RequestStatus.Merged or RequestStatus.Delivered)
            throw new AppException(409,
                $"Cannot raise a shortage partner request for assistance request '{assistanceRequest.ReferenceNumber}' in status '{assistanceRequest.Status}'.");

        if (assistanceRequest.CrisisEventId == Guid.Empty)
            throw new AppException(422,
                $"Assistance request '{assistanceRequest.ReferenceNumber}' is not associated with a CrisisEventId.");

        ResourceAllocation? linkedAllocation = null;
        if (request.PrimaryAllocationId.HasValue)
        {
            if (request.PrimaryAllocationId.Value == Guid.Empty)
                throw new AppException(422, "PrimaryAllocationId cannot be empty when specified.");

            linkedAllocation = await _allocationRepo.GetByIdAsync(request.PrimaryAllocationId.Value, ct)
                ?? throw new AppException(404, $"Primary allocation '{request.PrimaryAllocationId.Value}' was not found.");

            if (linkedAllocation.RequestId != assistanceRequest.Id)
                throw new AppException(422,
                    $"Allocation '{linkedAllocation.Id}' does not belong to assistance request '{assistanceRequest.ReferenceNumber}'.");
        }

        string allocNote = linkedAllocation is not null ? $" (Primary allocation {linkedAllocation.Id})" : string.Empty;
        string extra     = string.IsNullOrWhiteSpace(request.AdditionalNotes) ? string.Empty : $" Notes: {request.AdditionalNotes.Trim()}";
        string desc      = $"Shortage escalation for request {assistanceRequest.ReferenceNumber}{allocNote}.{extra}";

        if (desc.Length > 2000)
            desc = desc[..2000];

        var createInput = new CreatePartnerRequestInput
        {
            ToOrganisationId    = request.ToOrganisationId,
            FromOrganisationId  = request.FromOrganisationId,
            Type                = PartnerRequestType.ResourceRequest,
            Description         = desc,
            ResourceTypeId      = request.ResourceTypeId,
            Quantity            = request.ShortageQuantity,
            Unit                = request.Unit,
            AssistanceRequestId = assistanceRequest.Id,
            CrisisEventId       = assistanceRequest.CrisisEventId,
        };

        return await CreateCoreAsync(createInput, actor, assistanceRequest, linkedAllocation, ct);
    }

    // ================================================================
    //  Respond to Partner Request (Accept / Decline)
    // ================================================================

    /// <summary>
    /// Records a partner response (<see cref="PartnerRequestStatus.Accepted"/> or
    /// <see cref="PartnerRequestStatus.Declined"/>) on a <see cref="PartnerRequestStatus.Pending"/>
    /// request inside a transaction. Enforces target organisation ownership when called by
    /// <see cref="UserRole.PartnerOfficer"/>.
    /// </summary>
    public async Task<PartnerRequestDto> RespondAsync(
        Guid id,
        RespondPartnerRequestInput request,
        Guid actorId,
        UserRole actorRole,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(
            _userRepo, actorId, ct,
            UserRole.PartnerOfficer, UserRole.EmergencyCoordinator);

        if (request.Status is not (PartnerRequestStatus.Accepted or PartnerRequestStatus.Declined))
            throw new AppException(422,
                $"Invalid partner response status '{request.Status}'. Must be Accepted or Declined.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var entity = await _partnerRepo.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, $"Partner request '{id}' was not found.");

            if (entity.Status != PartnerRequestStatus.Pending)
                throw new AppException(409,
                    $"Partner request '{id}' has already been responded to ({entity.Status}).");

            if (actor.Role == UserRole.PartnerOfficer)
            {
                if (!actor.OrganisationId.HasValue)
                    throw new AppException(403,
                        "PartnerOfficer must be assigned to an organisation to respond to partner requests.");

                if (entity.RequestingOrganisationId == actor.OrganisationId.Value)
                    throw new AppException(403,
                        "A PartnerOfficer cannot accept or decline their own organisation's outgoing request.");

                if (entity.PartnerOrganisationId != actor.OrganisationId.Value)
                    throw new AppException(403,
                        "PartnerOfficer may only respond to requests directed to their own organisation.");
            }

            var prevStatus = entity.Status;
            entity.Status         = request.Status;
            entity.RespondedAtUtc = DateTime.UtcNow;

            await _partnerRepo.UpdateAsync(entity, innerCt);

            string noteSuffix = string.IsNullOrWhiteSpace(request.ResponseNotes)
                ? string.Empty
                : $" Response notes: {request.ResponseNotes.Trim()}";

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "PARTNER_REQUEST_RESPONDED", "PartnerRequest", entity.Id.ToString(),
                $"Partner request {entity.Status}.{noteSuffix}",
                originalValue: prevStatus.ToString(),
                newValue: entity.Status.ToString(),
                ct: innerCt);

            await _outbox.EnqueueAsync(
                PartnerEventTypes.PartnerRequestResponded,
                new
                {
                    partnerRequestId = entity.Id,
                    fromOrganisationId = entity.RequestingOrganisationId,
                    toOrganisationId = entity.PartnerOrganisationId,
                    status = entity.Status.ToString().ToLowerInvariant(),
                    respondedByUserId = actor.Id,
                    respondedAtUtc = entity.RespondedAtUtc,
                },
                $"partner-resp:{entity.Id}:{entity.Status}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return await MapToDtoAsync(
                entity,
                new Dictionary<Guid, string>(),
                new Dictionary<Guid, string>(),
                new Dictionary<Guid, string>(),
                new Dictionary<Guid, string>(),
                innerCt);
        }, ct);
    }

    // ================================================================
    //  Core Creation & Validation Pipeline
    // ================================================================

    private async Task<PartnerRequestDto> CreateCoreAsync(
        CreatePartnerRequestInput request,
        User actor,
        AssistanceRequest? assistanceRequest,
        ResourceAllocation? linkedAllocation,
        CancellationToken ct)
    {
        if (request.ToOrganisationId == Guid.Empty)
            throw new AppException(422, "A valid ToOrganisationId is required.");

        if (request.CrisisEventId == Guid.Empty)
            throw new AppException(422, "A valid CrisisEventId is required.");

        if (!Enum.IsDefined(request.Type))
            throw new AppException(422, $"Invalid PartnerRequestType '{request.Type}'.");

        if (string.IsNullOrWhiteSpace(request.Description))
            throw new AppException(422, "Partner request description is required.");

        if (request.Description.Trim().Length > 2000)
            throw new AppException(422, "Description cannot exceed 2000 characters.");

        Guid fromOrgId = request.FromOrganisationId ?? actor.OrganisationId
            ?? throw new AppException(422,
                "FromOrganisationId is required when the current user is not assigned to an organisation.");

        if (fromOrgId == Guid.Empty)
            throw new AppException(422, "FromOrganisationId cannot be empty.");

        if (actor.Role == UserRole.PartnerOfficer)
        {
            if (!actor.OrganisationId.HasValue)
                throw new AppException(403,
                    "PartnerOfficer must be assigned to an organisation to issue partner requests.");

            if (fromOrgId != actor.OrganisationId.Value)
                throw new AppException(403,
                    "PartnerOfficer cannot issue partner requests on behalf of another organisation.");
        }

        if (fromOrgId == request.ToOrganisationId)
            throw new AppException(422, "Cannot send a partner request to the same organisation.");

        if (request.Type == PartnerRequestType.ResourceRequest)
        {
            if (!request.ResourceTypeId.HasValue || request.ResourceTypeId.Value == Guid.Empty)
                throw new AppException(422, "ResourceTypeId is required for a ResourceRequest.");

            if (!request.Quantity.HasValue || request.Quantity.Value <= 0m)
                throw new AppException(422, "A positive Quantity is required for a ResourceRequest.");
        }
        else if (request.Quantity is <= 0m)
        {
            throw new AppException(422, "Quantity must be positive when specified.");
        }

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var fromOrg = await _contextRepo.GetOrganisationByIdAsync(fromOrgId, innerCt)
                ?? throw new AppException(404, $"Requesting organisation '{fromOrgId}' was not found.");

            var toOrg = await _contextRepo.GetOrganisationByIdAsync(request.ToOrganisationId, innerCt)
                ?? throw new AppException(404, $"Partner organisation '{request.ToOrganisationId}' was not found.");

            if (!toOrg.IsActive)
                throw new AppException(409, $"Partner organisation '{toOrg.Name}' is inactive.");

            var crisis = await _contextRepo.GetCrisisEventByIdAsync(request.CrisisEventId, innerCt)
                ?? throw new AppException(404, $"Crisis event '{request.CrisisEventId}' was not found.");

            ResourceType? resourceType = null;
            if (request.ResourceTypeId.HasValue)
            {
                if (request.ResourceTypeId.Value == Guid.Empty)
                    throw new AppException(422, "ResourceTypeId cannot be empty when specified.");

                resourceType = await _resourceTypeRepo.GetByIdAsync(request.ResourceTypeId.Value, innerCt)
                    ?? throw new AppException(404, $"Resource type '{request.ResourceTypeId.Value}' was not found.");

                if (!string.IsNullOrWhiteSpace(request.Unit) &&
                    !string.Equals(request.Unit.Trim(), resourceType.Unit.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    throw new AppException(422,
                        $"Unit mismatch: requested '{request.Unit.Trim()}', but resource type '{resourceType.Name}' uses '{resourceType.Unit}'.");
                }
            }

            if (request.AssistanceRequestId.HasValue && assistanceRequest is null)
            {
                if (request.AssistanceRequestId.Value == Guid.Empty)
                    throw new AppException(422, "AssistanceRequestId cannot be empty when specified.");

                assistanceRequest = await _requestRepo.GetByIdAsync(request.AssistanceRequestId.Value, innerCt)
                    ?? throw new AppException(404, $"Assistance request '{request.AssistanceRequestId.Value}' was not found.");

                if (assistanceRequest.Status is RequestStatus.Closed or RequestStatus.Rejected or RequestStatus.Merged)
                    throw new AppException(409,
                        $"Assistance request '{assistanceRequest.ReferenceNumber}' is in status '{assistanceRequest.Status}'.");
            }

            // Duplicate guard: prevent duplicate Pending partner request for same org pair, crisis, type & resource
            var (existingPending, _) = await _partnerRepo.ListAsync(
                crisisEventId:      request.CrisisEventId,
                toOrganisationId:   request.ToOrganisationId,
                fromOrganisationId: fromOrgId,
                type:               request.Type,
                status:             PartnerRequestStatus.Pending,
                search:             null,
                page:               1,
                pageSize:           500,
                sortBy:             null,
                sortDescending:     false,
                ct:                 innerCt);

            bool duplicateExists = existingPending.Any(p =>
                p.ResourceTypeId == request.ResourceTypeId &&
                (request.AssistanceRequestId is null || p.Description.Contains(assistanceRequest?.ReferenceNumber ?? string.Empty, StringComparison.OrdinalIgnoreCase)));

            if (duplicateExists)
                throw new AppException(409,
                    $"A pending {request.Type} partner request from '{fromOrg.Name}' to '{toOrg.Name}' for crisis '{crisis.Name}' already exists.");

            var entity = new PartnerRequest
            {
                Id                       = Guid.NewGuid(),
                RequestingOrganisationId = fromOrg.Id,
                PartnerOrganisationId    = toOrg.Id,
                Type                     = request.Type,
                Description              = request.Description.Trim(),
                ResourceTypeId           = request.ResourceTypeId,
                Quantity                 = request.Quantity,
                Status                   = PartnerRequestStatus.Pending,
                CrisisEventId            = crisis.Id,
                CreatedByUserId          = actor.Id,
                CreatedAtUtc             = DateTime.UtcNow,
                RespondedAtUtc           = null,
            };

            await _partnerRepo.AddAsync(entity, innerCt);

            await _auditService.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "PARTNER_REQUEST_CREATED", "PartnerRequest", entity.Id.ToString(),
                $"Issued {entity.Type} from '{fromOrg.Name}' to '{toOrg.Name}' for crisis '{crisis.Name}'" +
                (resourceType is not null ? $" ({entity.Quantity:0.##} {resourceType.Unit} of {resourceType.Name})." : "."),
                newValue: JsonSerializer.Serialize(new { entity.Type, entity.ResourceTypeId, entity.Quantity, entity.Status }, JsonOptions),
                ct: innerCt);

            await _outbox.EnqueueAsync(
                PartnerEventTypes.PartnerRequestCreated,
                new
                {
                    partnerRequestId = entity.Id,
                    fromOrganisationId = fromOrg.Id,
                    toOrganisationId = toOrg.Id,
                    type = entity.Type.ToString().ToLowerInvariant(),
                    resourceTypeId = entity.ResourceTypeId,
                    quantity = entity.Quantity,
                    crisisEventId = crisis.Id,
                    status = entity.Status.ToString().ToLowerInvariant(),
                    createdAtUtc = entity.CreatedAtUtc,
                },
                $"partner-created:{entity.Id}:{Guid.NewGuid():N}",
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new PartnerRequestDto(
                Id:                   entity.Id,
                FromOrganisationId:   fromOrg.Id,
                FromOrganisationName: fromOrg.Name,
                ToOrganisationId:     toOrg.Id,
                ToOrganisationName:   toOrg.Name,
                Type:                 entity.Type,
                Description:          entity.Description,
                ResourceTypeId:       entity.ResourceTypeId,
                ResourceTypeName:     resourceType?.Name,
                Quantity:             entity.Quantity,
                Status:               entity.Status,
                CrisisEventId:        crisis.Id,
                CrisisEventName:      crisis.Name,
                CreatedByUserId:      actor.Id,
                CreatedByUserName:    actor.FullName,
                CreatedAt:            entity.CreatedAtUtc,
                RespondedAt:          entity.RespondedAtUtc);
        }, ct);
    }

    // ================================================================
    //  DTO Mapping
    // ================================================================

    private async Task<PartnerRequestDto> MapToDtoAsync(
        PartnerRequest entity,
        Dictionary<Guid, string> orgCache,
        Dictionary<Guid, string> rtCache,
        Dictionary<Guid, string> crisisCache,
        Dictionary<Guid, string> userCache,
        CancellationToken ct)
    {
        if (!orgCache.TryGetValue(entity.RequestingOrganisationId, out var fromOrgName))
        {
            fromOrgName = (await _contextRepo.GetOrganisationByIdAsync(entity.RequestingOrganisationId, ct))?.Name
                ?? entity.RequestingOrganisationId.ToString();
            orgCache[entity.RequestingOrganisationId] = fromOrgName;
        }

        if (!orgCache.TryGetValue(entity.PartnerOrganisationId, out var toOrgName))
        {
            toOrgName = (await _contextRepo.GetOrganisationByIdAsync(entity.PartnerOrganisationId, ct))?.Name
                ?? entity.PartnerOrganisationId.ToString();
            orgCache[entity.PartnerOrganisationId] = toOrgName;
        }

        string? resourceTypeName = null;
        if (entity.ResourceTypeId.HasValue)
        {
            if (!rtCache.TryGetValue(entity.ResourceTypeId.Value, out resourceTypeName))
            {
                resourceTypeName = (await _resourceTypeRepo.GetByIdAsync(entity.ResourceTypeId.Value, ct))?.Name;
                if (resourceTypeName is not null)
                    rtCache[entity.ResourceTypeId.Value] = resourceTypeName;
            }
        }

        if (!crisisCache.TryGetValue(entity.CrisisEventId, out var crisisName))
        {
            crisisName = (await _contextRepo.GetCrisisEventByIdAsync(entity.CrisisEventId, ct))?.Name;
            if (crisisName is not null)
                crisisCache[entity.CrisisEventId] = crisisName;
        }

        if (!userCache.TryGetValue(entity.CreatedByUserId, out var createdByName))
        {
            createdByName = (await _userRepo.GetByIdAsync(entity.CreatedByUserId, ct))?.FullName;
            if (createdByName is not null)
                userCache[entity.CreatedByUserId] = createdByName;
        }

        return new PartnerRequestDto(
            Id:                   entity.Id,
            FromOrganisationId:   entity.RequestingOrganisationId,
            FromOrganisationName: fromOrgName,
            ToOrganisationId:     entity.PartnerOrganisationId,
            ToOrganisationName:   toOrgName,
            Type:                 entity.Type,
            Description:          entity.Description,
            ResourceTypeId:       entity.ResourceTypeId,
            ResourceTypeName:     resourceTypeName,
            Quantity:             entity.Quantity,
            Status:               entity.Status,
            CrisisEventId:        entity.CrisisEventId,
            CrisisEventName:      crisisName,
            CreatedByUserId:      entity.CreatedByUserId,
            CreatedByUserName:    createdByName,
            CreatedAt:            entity.CreatedAtUtc,
            RespondedAt:          entity.RespondedAtUtc);
    }
}
