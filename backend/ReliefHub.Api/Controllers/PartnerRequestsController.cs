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
/// Manages external partner resource requests and supply-chain shortage appeals (Phase 3.7).
/// Available under both api/partner-requests and api/logistics/partner-requests.
/// Restricted strictly to <see cref="UserRole.PartnerOfficer"/> and <see cref="UserRole.EmergencyCoordinator"/>.
/// </summary>
[ApiController]
[Route("api/partner-requests")]
[Route("api/logistics/partner-requests")]
[Authorize(Roles = $"{Roles.PartnerOfficer},{Roles.EmergencyCoordinator}")]
public class PartnerRequestsController : ControllerBase
{
    private readonly IPartnerRequestService _partnerRequestService;

    public PartnerRequestsController(IPartnerRequestService partnerRequestService)
    {
        _partnerRequestService = partnerRequestService;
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
    /// Returns a filtered, searchable, and paginated list of partner resource requests.
    /// PartnerOfficers only receive requests involving their assigned organisation.
    /// Emits <c>X-Total-Count</c> and returns a plain JSON array matching <c>docs/api-contract.md</c>.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PartnerRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<PartnerRequestDto>>> List(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] Guid? toOrganisationId,
        [FromQuery] Guid? fromOrganisationId,
        [FromQuery] PartnerRequestType? type,
        [FromQuery] PartnerRequestStatus? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDescending = false,
        CancellationToken ct = default)
    {
        var filters = new PartnerRequestFilterParams(crisisEventId, toOrganisationId, fromOrganisationId, type, status, search, page, pageSize, sortBy, sortDescending);
        var result = await _partnerRequestService.ListAsync(filters, ActorId, ActorRole, ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>
    /// Retrieves a single partner resource request by identifier.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PartnerRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PartnerRequestDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await _partnerRequestService.GetByIdAsync(id, ActorId, ActorRole, ct);
        return Ok(result);
    }

    /// <summary>
    /// Creates a direct resource request to an external partner organisation.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(PartnerRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PartnerRequestDto>> Create(
        [FromBody] CreatePartnerRequestInput request,
        CancellationToken ct)
    {
        var created = await _partnerRequestService.CreateAsync(request, ActorId, ActorRole, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Raises a partner request from an unresolved shortage recommendation.
    /// </summary>
    [HttpPost("shortage")]
    [ProducesResponseType(typeof(PartnerRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PartnerRequestDto>> RaiseFromShortage(
        [FromBody] RaisePartnerRequestFromShortageInput request,
        CancellationToken ct)
    {
        var created = await _partnerRequestService.RaiseFromShortageAsync(request, ActorId, ActorRole, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Records an external partner's response (<see cref="PartnerRequestStatus.Accepted"/> or <see cref="PartnerRequestStatus.Declined"/>).
    /// </summary>
    [HttpPut("{id:guid}/respond")]
    [ProducesResponseType(typeof(PartnerRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PartnerRequestDto>> Respond(
        Guid id,
        [FromBody] RespondPartnerRequestInput response,
        CancellationToken ct)
    {
        var updated = await _partnerRequestService.RespondAsync(id, response, ActorId, ActorRole, ct);
        return Ok(updated);
    }
}
