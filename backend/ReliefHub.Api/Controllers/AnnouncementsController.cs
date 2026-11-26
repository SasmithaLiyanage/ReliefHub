using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Notifications;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>Emergency public announcements CRUD and EmergencyCoordinator-approved publishing.</summary>
[ApiController]
[Route("api/announcements")]
public class AnnouncementsController : ControllerBase
{
    private readonly INotificationService _notifications;

    public AnnouncementsController(INotificationService notifications) => _notifications = notifications;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lists emergency announcements with filtering, sorting, and pagination.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(IReadOnlyList<EmergencyAnnouncementDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmergencyAnnouncementDto>>> List(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] bool? publishedOnly,
        [FromQuery] Severity? severity,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _notifications.ListAnnouncementsAsync(
            new AnnouncementFilterQuery(crisisEventId, publishedOnly, severity, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Gets a single emergency announcement by ID.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.AuthenticatedUser)]
    [ProducesResponseType(typeof(EmergencyAnnouncementDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmergencyAnnouncementDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _notifications.GetAnnouncementByIdAsync(id, ct));

    /// <summary>Creates a draft emergency announcement.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.ManageCommunications)]
    [ProducesResponseType(typeof(EmergencyAnnouncementDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmergencyAnnouncementDto>> Create([FromBody] CreateAnnouncementRequest req, CancellationToken ct)
    {
        var created = await _notifications.CreateAnnouncementAsync(ActorId, req, Ip, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Updates an unpublished draft emergency announcement.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageCommunications)]
    [ProducesResponseType(typeof(EmergencyAnnouncementDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmergencyAnnouncementDto>> Update(Guid id, [FromBody] UpdateAnnouncementRequest req, CancellationToken ct)
        => Ok(await _notifications.UpdateAnnouncementAsync(ActorId, id, req, Ip, ct));

    /// <summary>Deletes an unpublished draft emergency announcement.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageCommunications)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _notifications.DeleteAnnouncementAsync(ActorId, id, Ip, ct);
        return NoContent();
    }

    /// <summary>Approves and publishes an emergency announcement (requires EmergencyCoordinator).</summary>
    [HttpPost("{id:guid}/publish")]
    [Authorize(Policy = Policies.ApproveCriticalActions)]
    [ProducesResponseType(typeof(EmergencyAnnouncementDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmergencyAnnouncementDto>> Publish(Guid id, CancellationToken ct)
        => Ok(await _notifications.PublishAnnouncementAsync(ActorId, id, Ip, ct));
}
