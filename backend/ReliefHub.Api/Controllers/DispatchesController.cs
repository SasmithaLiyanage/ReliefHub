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
/// Manages dispatch lifecycles, logistics shipments, and vehicle tracking (Phase 3.6).
/// Available under both api/dispatches and api/logistics/dispatches.
/// </summary>
[ApiController]
[Route("api/dispatches")]
[Route("api/logistics/dispatches")]
[Authorize]
public class DispatchesController : ControllerBase
{
    private readonly IDispatchService _dispatchService;

    public DispatchesController(IDispatchService dispatchService)
    {
        _dispatchService = dispatchService;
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
    /// Returns a paginated, filtered, and searchable list of dispatch records.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(PagedResult<DispatchRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<DispatchRecordDto>>> List(
        [FromQuery] Guid? resourceAllocationId,
        [FromQuery] DispatchStatus? status,
        [FromQuery] string? driverSearch,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDescending = false,
        CancellationToken ct = default)
    {
        var filters = new DispatchFilterParams(resourceAllocationId, status, driverSearch, page, pageSize, sortBy, sortDescending);
        var result = await _dispatchService.ListAsync(filters, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result);
    }

    /// <summary>
    /// Retrieves a single dispatch record by identifier.
    /// </summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(DispatchRecordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DispatchRecordDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _dispatchService.GetByIdAsync(id, ct);
        return Ok(result);
    }

    /// <summary>
    /// Retrieves a dispatch record associated with a specific allocation identifier.
    /// </summary>
    [HttpGet("allocation/{allocationId:guid}")]
    [Authorize(Policy = Policies.StaffUser)]
    [ProducesResponseType(typeof(DispatchRecordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DispatchRecordDto>> GetByAllocationId(Guid allocationId, CancellationToken ct)
    {
        var result = await _dispatchService.GetByAllocationIdAsync(allocationId, ct);
        return Ok(result);
    }

    /// <summary>
    /// Schedules a new dispatch shipment for an approved/committed allocation (ResourceManager or EmergencyCoordinator).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(DispatchRecordDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DispatchRecordDto>> Create(
        [FromBody] CreateDispatchRequest request,
        CancellationToken ct)
    {
        var created = await _dispatchService.CreateAsync(request, ActorId, ActorRole, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Updates the dispatch status (Scheduled -> InTransit -> Delivered or Failed).
    /// Consumes inventory on Delivered; releases reservation on Failed.
    /// </summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Policy = Policies.ManageLogistics)]
    [ProducesResponseType(typeof(DispatchRecordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DispatchRecordDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateDispatchStatusRequest request,
        CancellationToken ct)
    {
        var updated = await _dispatchService.UpdateStatusAsync(id, request, ActorId, ActorRole, ct);
        return Ok(updated);
    }
}
