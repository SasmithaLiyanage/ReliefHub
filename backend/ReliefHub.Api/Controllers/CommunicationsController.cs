using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Notifications;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Controllers;

/// <summary>Emergency multi-channel communication broadcasts and multilingual templates.</summary>
[ApiController]
[Route("api/communications")]
public class CommunicationsController : ControllerBase
{
    private readonly INotificationService _notifications;

    public CommunicationsController(INotificationService notifications) => _notifications = notifications;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lists communication broadcast batches with filtering, sorting, and pagination.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ManageCommunications)]
    [ProducesResponseType(typeof(IReadOnlyList<CommunicationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<CommunicationDto>>> List(
        [FromQuery] Guid? crisisEventId,
        [FromQuery] CommunicationType? type,
        [FromQuery] CommunicationStatus? status,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _notifications.ListCommunicationsAsync(
            new CommunicationFilterQuery(crisisEventId, type, status, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Lists active multilingual communication templates.</summary>
    [HttpGet("templates")]
    [Authorize(Policy = Policies.ManageCommunications)]
    [ProducesResponseType(typeof(IReadOnlyList<CommunicationTemplateDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CommunicationTemplateDto>>> Templates(
        [FromQuery] string? language,
        CancellationToken ct = default)
        => Ok(await _notifications.ListTemplatesAsync(language, ct));

    /// <summary>Broadcasts an idempotent multi-channel alert (EmergencyCoordinator). Requires Idempotency-Key header.</summary>
    [HttpPost("broadcast")]
    [Authorize(Policy = Policies.SendBroadcast)]
    [ProducesResponseType(typeof(IReadOnlyList<CommunicationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<CommunicationDto>>> Broadcast(
        [FromBody] BroadcastCommunicationRequest req,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
        => Ok(await _notifications.BroadcastAsync(ActorId, req, idempotencyKey, Ip, ct));
}
