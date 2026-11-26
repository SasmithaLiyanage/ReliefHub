using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Admin;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>Disaster crisis event CRUD, declaration, and closure.</summary>
[ApiController]
[Route("api/crisis-events")]
public class CrisisEventsController : ControllerBase
{
    private readonly IAdminService _admin;

    public CrisisEventsController(IAdminService admin) => _admin = admin;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lists crisis events with computed request totals, filtering, sorting, and pagination.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(IReadOnlyList<CrisisEventDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<CrisisEventDto>>> List(
        [FromQuery] bool? active,
        [FromQuery] CrisisType? type,
        [FromQuery] CrisisStatus? status,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _admin.ListCrisisEventsAsync(
            new CrisisFilterQuery(active, type, status, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Gets a single crisis event by ID.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(CrisisEventDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CrisisEventDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _admin.GetCrisisEventByIdAsync(id, ct));

    /// <summary>Creates a new crisis event (EmergencyCoordinator declares active; SystemAdmin creates planned).</summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageCrises)]
    [ProducesResponseType(typeof(CrisisEventDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CrisisEventDto>> Create([FromBody] CreateCrisisEventRequest req, CancellationToken ct)
    {
        var created = await _admin.CreateCrisisEventAsync(ActorId, req, Ip, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Updates an existing crisis event.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageCrises)]
    [ProducesResponseType(typeof(CrisisEventDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CrisisEventDto>> Update(Guid id, [FromBody] UpdateCrisisEventRequest req, CancellationToken ct)
        => Ok(await _admin.UpdateCrisisEventAsync(ActorId, id, req, Ip, ct));

    /// <summary>Declares a planned or contained crisis event active (requires EmergencyCoordinator).</summary>
    [HttpPost("{id:guid}/declare")]
    [Authorize(Policy = Policies.ApproveCriticalActions)]
    [ProducesResponseType(typeof(CrisisEventDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CrisisEventDto>> Declare(Guid id, CancellationToken ct)
        => Ok(await _admin.DeclareCrisisEventAsync(ActorId, id, Ip, ct));

    /// <summary>Closes an active crisis event.</summary>
    [HttpPost("{id:guid}/close")]
    [Authorize(Policy = Policies.ManageCrises)]
    [ProducesResponseType(typeof(CrisisEventDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CrisisEventDto>> Close(Guid id, CancellationToken ct)
        => Ok(await _admin.CloseCrisisEventAsync(ActorId, id, Ip, ct));

    /// <summary>Deletes a crisis event that has no linked operational records.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageCrises)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _admin.DeleteCrisisEventAsync(ActorId, id, Ip, ct);
        return NoContent();
    }
}
