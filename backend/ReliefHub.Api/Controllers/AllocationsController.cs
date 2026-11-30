using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Logistics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>
/// Manages relief resource allocations, AI allocation proposals, shortage resolution, and HITL decision workflows (Phases 3.2, 3.5).
/// Available under both api/allocations and api/logistics/allocations.
/// </summary>
[ApiController]
[Route("api/allocations")]
[Route("api/logistics/allocations")]
[Authorize]
public class AllocationsController : ControllerBase
{
    private readonly IAllocationService _allocationService;

    public AllocationsController(IAllocationService allocationService)
    {
        _allocationService = allocationService;
    }

    private Guid ActorId
    {
        get
        {
            var raw = User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(raw, out var id) ? id : throw new AppException(401, "User ID claim is missing or invalid.");
        }
    }

    private UserRole ActorRole
    {
        get
        {
            var roleClaim = User.FindFirst("role")?.Value ?? User.FindFirst(ClaimTypes.Role)?.Value;
            return Enum.TryParse<UserRole>(roleClaim, true, out var role) ? role : UserRole.Citizen;
        }
    }

    /// <summary>
    /// Returns a filtered, searchable, and paginated list of resource allocations.
    /// Emits <c>X-Total-Count</c> and returns a plain JSON array matching <c>docs/api-contract.md</c>.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(IReadOnlyList<ResourceAllocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ResourceAllocationDto>>> List(
        [FromQuery] Guid? requestId,
        [FromQuery] Guid? resourceId,
        [FromQuery] Guid? warehouseId,
        [FromQuery] AllocationStatus? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDescending = false,
        CancellationToken ct = default)
    {
        var filters = new AllocationFilterParams(requestId, resourceId, warehouseId, status, search, page, pageSize, sortBy, sortDescending);
        var result = await _allocationService.ListAsync(filters, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>
    /// Retrieves a single resource allocation by identifier.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(ResourceAllocationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResourceAllocationDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _allocationService.GetByIdAsync(id, ct);
        return Ok(result);
    }

    /// <summary>
    /// Generates multi-criteria ranked warehouse allocation options for an assistance request (AI Proposal).
    /// </summary>
    [HttpPost("propose")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(AllocationProposalResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AllocationProposalResultDto>> Propose(
        [FromBody] ProposeAllocationRequest request,
        CancellationToken ct)
    {
        var proposal = await _allocationService.ProposeAsync(request, ActorId, ActorRole, null, ct);
        return Ok(proposal);
    }

    /// <summary>
    /// Creates a direct manual allocation with stock reservation (ResourceManager or EmergencyCoordinator).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(ResourceAllocationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ResourceAllocationDto>> Create(
        [FromBody] CreateAllocationRequest request,
        CancellationToken ct)
    {
        var created = await _allocationService.CreateDirectAllocationAsync(request, ActorId, ActorRole, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Updates an allocation status (e.g. <c>Requested</c> to <c>Allocated</c>).
    /// Direct transitions to <c>Dispatched</c> or <c>Delivered</c> are rejected with 409 Conflict
    /// because dispatch tracking and stock consumption must run through <c>POST /api/dispatches</c> and <c>PUT /api/dispatches/{id}/status</c>.
    /// </summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(ResourceAllocationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ResourceAllocationDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateAllocationStatusRequest request,
        CancellationToken ct)
    {
        var updated = await _allocationService.UpdateStatusAsync(id, request, ActorId, ActorRole, ct);
        return Ok(updated);
    }

    /// <summary>
    /// Resolves competing assistance requests against multi-warehouse inventory batches deterministically (Phase 3.2 ShortageResolver).
    /// </summary>
    [HttpPost("resolve-shortages")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(BatchShortageResolveResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<BatchShortageResolveResultDto>> ResolveShortages(
        [FromBody] BatchShortageResolveRequest request,
        [FromQuery] bool commitAllocations = false,
        CancellationToken ct = default)
    {
        var result = await _allocationService.ResolveShortagesAsync(request, ActorId, ActorRole, commitAllocations, null, ct);
        return Ok(result);
    }

    /// <summary>
    /// Human-In-The-Loop (HITL) approval or rejection of an AI resource allocation recommendation.
    /// Creates committed allocation records and reserves inventory upon approval.
    /// </summary>
    [HttpPost("recommendations/{id:guid}/decision")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(AllocationApprovalResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AllocationApprovalResultDto>> DecideRecommendation(
        Guid id,
        [FromBody] ApproveAllocationRecommendationRequest request,
        CancellationToken ct)
    {
        var result = await _allocationService.DecideRecommendationAsync(id, request, ActorId, ActorRole, ct);
        return Ok(result);
    }
}
