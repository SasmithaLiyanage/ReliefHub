using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs.Admin;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Api.Controllers;

/// <summary>System administration endpoints for audit trail search and live system health diagnostics.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = Policies.AdminAccess)]
public class AdminController : ControllerBase
{
    private readonly IAdminService _admin;

    public AdminController(IAdminService admin) => _admin = admin;

    /// <summary>Searches, filters, sorts, and paginates audit log events.</summary>
    [HttpGet("audit")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminAuditEventDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AdminAuditEventDto>>> Audit(
        [FromQuery] bool? aiRelated,
        [FromQuery] string? entityType,
        [FromQuery] Guid? userId,
        [FromQuery] string? action,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _admin.ListAuditEventsAsync(
            new AuditFilterQuery(aiRelated, entityType, userId, action, from, to, search, sortBy, sortDir, page, pageSize),
            ct);
        Response.Headers["X-Total-Count"] = result.TotalCount.ToString();
        return Ok(result.Items);
    }

    /// <summary>Returns live health status of database, outbox backlog, recent failures, and external services.</summary>
    [HttpGet("system-health")]
    [ProducesResponseType(typeof(IReadOnlyList<SystemServiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<SystemServiceDto>>> SystemHealth(CancellationToken ct)
        => Ok(await _admin.GetSystemHealthAsync(ct));
}
